using System.Text.Json;
using LexWatch.Api.Retrieval;
using Pgvector;

namespace LexWatch.Tests;

[Collection("pg")]
public class RetrievalLabSqlTests(PostgresFixture pg)
{
    [Fact]
    public async Task Offline_baseline_rankings_match_production_SQL_on_every_query()
    {
        await pg.ResetAsync();
        var root = Directory.GetParent(Directory.GetParent(LawFixtures.Dir)!.FullName)!.FullName;
        using var report = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "eval/results/free_retrieval_lab_2026-12-13.json")));
        var cases = report.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(c => c.GetProperty("id").GetString()!);
        var cache = RetrievalEval.Cache();
        foreach (var id in RetrievalEval.Laws)
        {
            var run = await Seed.RunAsync(pg);
            var (name, evidence) = await RetrievalEval.LawAsync(id, run.Id);
            var chunks = ArticleIndexer.Build(run.Id, evidence);
            foreach (var chunk in chunks)
            {
                chunk.Embedding = new Vector(cache[RetrievalEval.Key("passage", chunk.Text)]);
                chunk.EmbedModel = RetrievalEval.Model;
            }
            await using var db = pg.CreateDb();
            db.Evidence.AddRange(evidence);
            db.ArticleChunks.AddRange(chunks);
            await db.SaveChangesAsync();
            foreach (var q in RetrievalEval.Queries().Where(q => q.LawId == id))
            {
                var query = RetrievalEval.Build(q, name);
                foreach (var (mode, key) in new[] { (SearchMode.Bm25, "bm25-bigram"), (SearchMode.Dense, "dense-cache"), (SearchMode.Hybrid, "hybrid-bigram") })
                {
                    var hits = await HybridSearch.SearchAsync(db, run.Id, query.Tokens,
                        cache[RetrievalEval.Key("query", query.Text)], RetrievalEval.Model, mode, 20);
                    var expected = cases[q.Id].GetProperty("methods").GetProperty(key).GetProperty("ranking").EnumerateArray().Select(x=>x.GetString());
                    Assert.Equal(expected, hits.Select(h=>h.EvidenceId));
                }
            }
        }
    }
}
