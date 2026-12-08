using LexWatch.Api.LawApi;
using LexWatch.Api.Ai;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LexWatch.Tests;

public class LawApiClientTests
{
    [Fact]
    public async Task Recorded_articles_match_the_same_mst_refetch_source_digest()
    {
        using var golden = JsonDocument.Parse(LawFixtures.Read("../retrieval/provenance_golden.json"));
        var client = LawFixtures.Client(_ => LawFixtures.Json(LawFixtures.Read("recorded/law_004750.json")));
        foreach (var item in golden.RootElement.GetProperty("recorded_articles").EnumerateArray())
        {
            var law = new LexWatch.Api.Data.Entities.LawChange
            {
                LawId = item.GetProperty("law_id").GetString()!, Mst = item.GetProperty("mst").GetString()!
            };
            var article = item.GetProperty("article").GetString();
            var response = Assert.IsType<LawApiResult<LawBody>.Ok>(await client.GetLawAsync(law.LawId, law.Mst));
            var row = new LexWatch.Api.Data.Entities.Evidence
            {
                EvidenceId = $"law:{law.LawId}:{article}", Kind = "law",
                Body = response.Value.Articles.Single(a => a.Number == article).Text
            };
            var fetched = EvidenceContent.FromFetch(row, law);
            var refetched = item.GetProperty("refetch").Deserialize<Evidence>()!;
            Assert.Equal(item.GetProperty("sha256").GetString(), refetched.Source_sha256);
            Assert.Equal(law.Mst, refetched.Source_mst);
            Assert.Equal(refetched.Source_sha256, fetched.Source_sha256);
            EvidenceContent.CheckIdentities([fetched, refetched]);
            Assert.Equal(row.Body, EvidenceContent.Merge(fetched, refetched).Body);
            row.Body = "이전 수집에서 일부만 저장한 본문";
            Assert.Throws<EvidenceHold>(() => EvidenceContent.CheckIdentities([EvidenceContent.FromFetch(row, law), refetched]));
        }
    }

    [Fact]
    public void Repeated_article_suffix_is_not_a_numeric_alias()
    {
        Assert.Equal("law:1:제10조조", EvidenceContent.Key("law:1:제10조조"));
        Assert.Equal("law:1:제10조의2", EvidenceContent.Key("law:1:10의2조"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Same_excerpt_with_unknown_completeness_remains_truncated(bool reverse)
    {
        Evidence Source(bool truncated) => new() { Id = "prec:1", Kind = "precedent", Body = "일부",
            Content_level = EvidenceContent_level.Source_text, Source_sha256 = EvidenceContent.Digest("일부 원문"),
            Body_sha256 = EvidenceContent.Digest("일부"), Truncated = truncated, Passages = [] };
        Assert.True(EvidenceContent.Merge(Source(reverse), Source(!reverse)).Truncated);
        var whole = Source(false);
        whole.Body = "일부 원문";
        whole.Body_sha256 = whole.Source_sha256;
        Assert.False(EvidenceContent.Merge(whole, Source(true)).Truncated);
    }

    [Fact]
    public async Task Parses_recorded_list()
    {
        var c = LawFixtures.Client(LawFixtures.Recorded);
        var r = Assert.IsType<LawApiResult<IReadOnlyList<LawListItem>>.Ok>(
            await c.ListPromulgatedAsync(new(2026, 11, 3), new(2026, 11, 4)));
        Assert.Equal(3, r.Value.Count);
        var first = r.Value[0];
        Assert.Equal("001872", first.LawId);
        Assert.Equal("근로기준법", first.LawName);
        Assert.Equal(new DateOnly(2026, 11, 4), first.PromulgationDate);
        Assert.Equal(new DateOnly(2027, 5, 5), first.EffectiveDate);
    }

    [Fact]
    public async Task Empty_list_is_ok_not_error()
    {
        var c = LawFixtures.Client(_ => LawFixtures.Json(LawFixtures.Read("empty_list.json")));
        var r = Assert.IsType<LawApiResult<IReadOnlyList<LawListItem>>.Ok>(
            await c.ListPromulgatedAsync(new(2026, 11, 3), new(2026, 11, 4)));
        Assert.Empty(r.Value);
    }

    [Fact]
    public async Task Error_body_with_200_is_error()
    {
        var c = LawFixtures.Client(_ => LawFixtures.Json(LawFixtures.Read("error_body.json")));
        var r = Assert.IsType<LawApiResult<IReadOnlyList<LawListItem>>.Error>(
            await c.ListPromulgatedAsync(new(2026, 11, 3), new(2026, 11, 4)));
        Assert.Equal("LAW_API_ERROR_BODY", r.Code);
    }

    [Fact]
    public async Task Error_body_with_200_is_error_for_law_and_oldnew()
    {
        var c = LawFixtures.Client(_ => LawFixtures.Json(LawFixtures.Read("error_body.json")));
        Assert.Equal("LAW_API_ERROR_BODY", Assert.IsType<LawApiResult<LawBody>.Error>(await c.GetLawAsync("001872")).Code);
        Assert.Equal("LAW_API_ERROR_BODY", Assert.IsType<LawApiResult<OldNewBody>.Error>(await c.GetOldNewAsync("001872")).Code);
    }

    [Fact]
    public async Task Http_failure_and_html_are_errors_without_leaking_oc()
    {
        var c = LawFixtures.Client(_ => LawFixtures.Json("oops", System.Net.HttpStatusCode.BadGateway));
        var e = Assert.IsType<LawApiResult<LawBody>.Error>(await c.GetLawAsync("001872"));
        Assert.Equal("LAW_API_HTTP_502", e.Code);
        Assert.DoesNotContain("OCSECRET", e.Message);
        var c2 = LawFixtures.Client(_ => LawFixtures.Json("<html>x</html>"));
        Assert.Equal("LAW_API_ERROR_BODY", Assert.IsType<LawApiResult<LawBody>.Error>(await c2.GetLawAsync("001872")).Code);
    }

    [Fact]
    public async Task Parses_law_and_oldnew()
    {
        var c = LawFixtures.Client(LawFixtures.Recorded);
        var law = Assert.IsType<LawApiResult<LawBody>.Ok>(await c.GetLawAsync("001872", "100001")).Value;
        Assert.Equal("근로기준법", law.LawName);
        Assert.Equal(["제50조", "제56조"], law.Articles.Select(a => a.Number));
        var on = Assert.IsType<LawApiResult<OldNewBody>.Ok>(await c.GetOldNewAsync("001872", "100001")).Value;
        Assert.True(on.Exists);
        var a50 = on.Articles.Single(a => a.Number == "제50조");
        Assert.Contains("구조문 예시", a50.OldText);
        Assert.Contains("40시간", a50.NewText);
    }

    [Fact]
    public async Task Calls_use_mst_when_given_and_id_otherwise()
    {
        var urls = new List<string>();
        var c = LawFixtures.Client(r => { urls.Add(r.RequestUri!.Query); return LawFixtures.Recorded(r); });
        await c.GetLawAsync("001872", "100001");
        await c.GetOldNewAsync("001872", "100001");
        await c.GetOldNewAsync("001872");
        Assert.Contains("MST=100001", urls[0]);
        Assert.Contains("MST=100001", urls[1]);
        Assert.DoesNotContain("ID=", urls[1]);
        Assert.Contains("ID=001872", urls[2]);
    }

    [Fact]
    public async Task List_carries_mst()
    {
        var c = LawFixtures.Client(LawFixtures.Recorded);
        var r = Assert.IsType<LawApiResult<IReadOnlyList<LawListItem>>.Ok>(
            await c.ListPromulgatedAsync(new(2026, 11, 3), new(2026, 11, 4)));
        Assert.Equal(["100001", "100002", "100003"], r.Value.Select(i => i.Mst));
    }

    [Fact]
    public async Task Oc_never_reaches_logs_through_the_di_pipeline()
    {
        var sink = new CapturingLoggerProvider();
        var sc = new ServiceCollection();
        sc.AddLogging(b => b.SetMinimumLevel(LogLevel.Trace).AddProvider(sink));
        sc.AddLawApi();
        sc.AddSingleton(new LawApiOptions("OCSECRET"));
        sc.AddHttpClient<LawApiClient>().ConfigurePrimaryHttpMessageHandler(() => new StubHandler(LawFixtures.Recorded));
        await using var sp = sc.BuildServiceProvider();
        var client = sp.GetRequiredService<LawApiClient>();
        Assert.IsType<LawApiResult<LawBody>.Ok>(await client.GetLawAsync("001872", "100001"));
        Assert.IsType<LawApiResult<LawBody>.Error>(await client.GetLawAsync("x", "999")); // 오류 본문 경로
        Assert.DoesNotContain(sink.Lines, l => l.Contains("OCSECRET"));
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public List<string> Lines { get; } = [];
        public ILogger CreateLogger(string category) => new L(this);
        public void Dispose() { }
        private sealed class L(CapturingLoggerProvider p) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel level) => true;
            public void Log<TState>(LogLevel level, EventId id, TState state, Exception? ex, Func<TState, Exception?, string> f)
            {
                lock (p.Lines) p.Lines.Add(f(state, ex) + " " + ex);
            }
        }
    }
}
