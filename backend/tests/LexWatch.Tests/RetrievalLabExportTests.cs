using System.Text.Json;
using LexWatch.RetrievalLab;

namespace LexWatch.Tests;

public class RetrievalLabExportTests
{
    private static string Root => Directory.GetParent(Directory.GetParent(LawFixtures.Dir)!.FullName)!.FullName;

    [Fact]
    public async Task Export_keeps_real_article_structure_and_query_contract_without_network()
    {
        var corpus = await CorpusExporter.ExportAsync(Root);
        Assert.Equal(36, corpus.Queries.Length);
        Assert.Equal(new[] { "001872", "010199", "011357" }, corpus.Laws.Select(l => l.Id));
        var law = Assert.Single(corpus.Laws, l => l.Id == "001872");
        Assert.Contains(law.Chunks, c => c.EvidenceId.EndsWith(":제44조의4") && c.Text.Contains("임금비용"));
        Assert.DoesNotContain(law.Chunks, c => c.Text.Trim().EndsWith("삭제"));
        foreach (var q in corpus.Queries)
        {
            var original = RetrievalEval.Queries().Single(x => x.Id == q.Id);
            var sourceLaw = corpus.Laws.Single(l => l.Id == q.LawId);
            var expected = RetrievalEval.Build(original, sourceLaw.Name);
            Assert.Equal(expected.Text, q.Text);
            Assert.Equal(expected.Tokens, q.Tokens);
            Assert.Equal(q.Text, string.Join("\n", q.Parts.Select(p => p.Text)));
            Assert.All(q.Answers, a => Assert.Contains(sourceLaw.Chunks, c => c.EvidenceId == a));
        }
    }

    [Fact]
    public async Task Export_is_byte_deterministic()
    {
        Assert.Equal(CorpusExporter.Serialize(await CorpusExporter.ExportAsync(Root)),
            CorpusExporter.Serialize(await CorpusExporter.ExportAsync(Root)));
    }

    [Fact]
    public async Task Local_handler_rejects_unrecognised_law_and_network_destinations()
    {
        using var http = new HttpClient(new FixtureLawHandler(Root));
        await Assert.ThrowsAsync<InvalidDataException>(() => http.GetAsync("https://www.law.go.kr/DRF/lawService.do?target=law&ID=999999"));
        await Assert.ThrowsAsync<InvalidDataException>(() => http.GetAsync("https://example.com/DRF/lawService.do?target=law&ID=001872"));
    }

    [Fact]
    public void Manifest_rejects_changed_vector_bytes_even_if_shape_and_text_key_are_valid()
    {
        var dir = Path.Combine(Path.GetTempPath(), "lexwatch-lab-" + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "vectors.json"), "[0.2,0.3]");
            var manifest = new SourceManifest(1, new() { ["vectors.json"] = new string('0', 64) }, "");
            Assert.Throws<InvalidDataException>(() => manifest.VerifyInputs(dir));
            Assert.Throws<InvalidDataException>(() => manifest.VerifyCorpus("unapproved"u8.ToArray()));
        }
        finally { Directory.Delete(dir, true); }
    }
}
