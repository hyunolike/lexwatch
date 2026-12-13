using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using LexWatch.Api.Data.Entities;
using LexWatch.Api.LawApi;
using LexWatch.Api.Retrieval;

namespace LexWatch.RetrievalLab;

public record LabPart(string Text, int Quota);
public record LabQuery(string Id, string LawId, string Type, string Text, string[] Tokens, LabPart[] Parts, string[] Answers);
public record LabChunk(string Id, string EvidenceId, int Ord, string Text, string[] Tokens);
public record LabLaw(string Id, string Name, LabChunk[] Chunks);
public record LabCorpus(int SchemaVersion, string Model, int Dim, Dictionary<string, string> Sources, LabLaw[] Laws, LabQuery[] Queries);
internal record QueryInput(string Id, string LawId, string Type, string? Query, string? Interest, string? ChangeTitle, string? ChangeText, string[] Answers);

public sealed class FixtureLawHandler(string root) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var uri = request.RequestUri!;
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        var id = query["ID"] ?? "";
        if (uri.Scheme != "https" || uri.Host != "www.law.go.kr" || uri.AbsolutePath != "/DRF/lawService.do"
            || query["target"] != "law" || !CorpusExporter.LawIds.Contains(id))
            throw new InvalidDataException("Only the pinned local law fixtures are supported.");
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(File.ReadAllText(Path.Combine(root, $"fixtures/lawapi/recorded/current/law_{id}.json")), Encoding.UTF8, "application/json")
        });
    }
}

public static class CorpusExporter
{
    public static readonly string[] LawIds = ["001872", "010199", "011357"];
    public static readonly string[] InputPaths = LawIds.Select(id => $"fixtures/lawapi/recorded/current/law_{id}.json")
        .Concat(["fixtures/retrieval/queries.jsonl", "fixtures/retrieval/embeddings.json"]).ToArray();
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
        { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Digest(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    public static byte[] Serialize(LabCorpus corpus) => Encoding.UTF8.GetBytes(JsonSerializer.Serialize(corpus, Json) + "\n");

    public static async Task<LabCorpus> ExportAsync(string root)
    {
        var inputJson = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
        var inputs = File.ReadAllLines(Path.Combine(root, "fixtures/retrieval/queries.jsonl"))
            .Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => JsonSerializer.Deserialize<QueryInput>(l, inputJson)!).ToArray();
        if (inputs.Length != 36 || inputs.Select(q => q.Id).Distinct().Count() != inputs.Length
            || inputs.Any(q => !LawIds.Contains(q.LawId))) throw new InvalidDataException("Expected 36 distinct pinned law queries.");
        using var http = new HttpClient(new FixtureLawHandler(root));
        var client = new LawApiClient(http, new LawApiOptions("local-fixture-only"));
        var laws = new List<LabLaw>();
        var queries = new List<LabQuery>();
        foreach (var id in LawIds)
        {
            if (await client.GetLawAsync(id) is not LawApiResult<LawBody>.Ok result)
                throw new InvalidDataException("Local law fixture did not parse.");
            var law = result.Value;
            var evidence = law.Articles.Select(a => new Evidence
            {
                RunId = Guid.Empty, EvidenceId = $"law:{id}:{a.Number}", Kind = "law",
                Title = a.Title == "" ? $"{law.LawName} {a.Number}" : $"{law.LawName} {a.Number}({a.Title})", Body = a.Text
            });
            var chunks = ArticleIndexer.Build(Guid.Empty, evidence)
                .Select(c => new LabChunk(c.ChunkId, c.EvidenceId, c.Ord, c.Text, c.Tokens)).ToArray();
            laws.Add(new(id, law.LawName, chunks));
            foreach (var q in inputs.Where(q => q.LawId == id))
            {
                SearchQuery search;
                LabPart[] parts;
                if (q.Type == "operational")
                {
                    if (string.IsNullOrWhiteSpace(q.Interest) || string.IsNullOrWhiteSpace(q.ChangeText))
                        throw new InvalidDataException("Incomplete operational query.");
                    var change = new Evidence
                    {
                        EvidenceId = $"oldnew:{id}:변경", Kind = "oldnew", Title = $"{law.LawName} 변경({q.ChangeTitle}) 신구조문 대비",
                        Body = $"[구조문]\n(없음)\n\n[신조문]\n{q.ChangeText}"
                    };
                    search = RetrievalQuery.Build(q.Interest, law.LawName, [change]);
                    parts = [new(RetrievalQuery.NewSegment(change), RetrievalQuery.NewQuota),
                        new(Regex.Match(change.Title, @"\(([^)]*)\)").Groups[1].Value, RetrievalQuery.TitleQuota),
                        new(q.Interest, RetrievalQuery.InterestQuota)];
                }
                else if (q.Type is "keyword" or "paraphrase" && !string.IsNullOrWhiteSpace(q.Query))
                {
                    search = new(q.Query, KoreanTokenizer.QueryTokens(q.Query, RetrievalQuery.MaxTokens));
                    parts = [new(q.Query, RetrievalQuery.MaxTokens)];
                }
                else throw new InvalidDataException("Unsupported query type.");
                var answers = q.Answers.Select(a => $"law:{id}:{a}").ToArray();
                if (answers.Length == 0 || answers.Distinct().Count() != answers.Length
                    || answers.Any(a => !chunks.Any(c => c.EvidenceId == a))) throw new InvalidDataException("Missing answer article.");
                queries.Add(new(q.Id, id, q.Type, search.Text, search.Tokens, parts, answers));
            }
        }
        var sources = InputPaths.ToDictionary(p => p, p => Digest(File.ReadAllBytes(Path.Combine(root, p))));
        return new(1, "@cf/baai/bge-m3", 1024, sources, laws.ToArray(), queries.OrderBy(q => q.Id, StringComparer.Ordinal).ToArray());
    }
}

public record SourceManifest(int SchemaVersion, Dictionary<string, string> Files, string CorpusSha256)
{
    public void VerifyInputs(string root)
    {
        if (SchemaVersion != 1 || !Files.Keys.Order().SequenceEqual(CorpusExporter.InputPaths.Order()))
            throw new InvalidDataException("Manifest must pin all five source files.");
        foreach (var (path, hash) in Files)
            if (CorpusExporter.Digest(File.ReadAllBytes(Path.Combine(root, path))) != hash)
                throw new InvalidDataException($"Pinned source digest mismatch: {path}");
    }

    public void VerifyCorpus(byte[] bytes)
    {
        if (CorpusSha256.Length != 64 || CorpusExporter.Digest(bytes) != CorpusSha256)
            throw new InvalidDataException("Pinned corpus digest mismatch; review the data change before updating the manifest.");
    }
}
