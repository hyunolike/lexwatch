using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LexWatch.Api.Demo;
using LexWatch.Api.Intake;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace LexWatch.Tests;

[Collection("pg")]
public class IntakeTests(PostgresFixture pg) : IAsyncLifetime
{
    public Task InitializeAsync() => pg.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;
    private WebApplicationFactory<Program> Factory() => new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
    { Environment.SetEnvironmentVariable("DATABASE_URL", pg.ConnectionString); });
    private static HttpClient Client(WebApplicationFactory<Program> f, string role = "partner")
    { var c = f.CreateClient(); c.DefaultRequestHeaders.Add("X-Demo-Role", role); return c; }
    private static async Task<JsonElement> Read(HttpResponseMessage r)
    { r.EnsureSuccessStatusCode(); return await r.Content.ReadFromJsonAsync<JsonElement>(); }
    private static async Task<Guid> Receive(HttpClient c, string sample = "new-clear") =>
        (await Read(await c.PostAsync($"/api/intake/samples/{sample}", null))).GetProperty("id").GetGuid();
    private static async Task<uint> Version(HttpClient c, Guid id) =>
        (await Read(await c.GetAsync($"/api/intake/{id}"))).GetProperty("version").GetUInt32();

    [Fact]
    public async Task Concurrent_receive_is_idempotent_and_receipt_has_no_input()
    {
        await using var f = Factory(); using var c = Client(f);
        var receipts = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => c.PostAsync("/api/intake/samples/new-clear", null)));
        var data = await Task.WhenAll(receipts.Select(Read));
        Assert.Single(data.Select(x => x.GetProperty("id").GetGuid()).Distinct());
        Assert.Single(data, x => x.GetProperty("created").GetBoolean());
        Assert.All(data, x => Assert.False(x.TryGetProperty("input", out _)));
        await using var db = pg.CreateDb();
        Assert.Equal(1, await db.Set<IntakeRequest>().CountAsync());
        Assert.Equal(1, await db.Set<IntakeNotice>().CountAsync());
        Assert.Equal(1, await db.Set<IntakeEvent>().CountAsync());
    }

    [Fact]
    public async Task Clear_is_atomic_final_and_replay_preserves_decision()
    {
        await using var f = Factory(); using var c = Client(f);
        var id = await Receive(c); var version = await Version(c, id);
        var body = new { version, action = "clear", reasonCode = "no_hits_reviewed" };
        var responses = await Task.WhenAll(c.PostAsJsonAsync($"/api/intake/{id}/decisions", body), c.PostAsJsonAsync($"/api/intake/{id}/decisions", body));
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(id, await Receive(c));
        var d = await Read(await c.GetAsync($"/api/intake/{id}"));
        Assert.Equal("Assigned", d.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsJsonAsync($"/api/intake/{id}/recheck", new { version = await Version(c,id) })).StatusCode);
        await using var db = pg.CreateDb();
        Assert.Equal(1, await db.Set<IntakeNotice>().CountAsync(n => n.Kind == "assigned"));
        Assert.Equal(1, await db.Set<IntakeEvent>().CountAsync(e => e.Kind == "clear"));
    }

    [Theory]
    [InlineData("same-matter-opponent")]
    [InlineData("other-matter-opponent")]
    [InlineData("missing-opponent")]
    public async Task Restrictions_and_missing_info_cannot_be_cleared(string sample)
    {
        await using var f = Factory(); using var c = Client(f); var id = await Receive(c, sample);
        var r = await c.PostAsJsonAsync($"/api/intake/{id}/decisions", new { version = await Version(c,id), action = "clear", reasonCode = "no_hits_reviewed" });
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        await using var db = pg.CreateDb();
        Assert.False(await db.Set<IntakeNotice>().AnyAsync(n => n.Kind == "assigned"));
        Assert.False(await db.Set<IntakeEvent>().AnyAsync(e => e.Kind == "clear"));
    }

    [Fact]
    public async Task Registry_change_requires_recheck_and_old_request_version_is_rejected()
    {
        await using var f = Factory(); using var c = Client(f); var id = await Receive(c); var version = await Version(c,id);
        await using (var db = pg.CreateDb())
        { var registry = await db.Set<IntakeRegistry>().SingleAsync(); registry.DataJson = IntakeJson.Write(IntakeSamples.Registry with { Consultations = [] }); await db.SaveChangesAsync(); }
        var stale = await c.PostAsJsonAsync($"/api/intake/{id}/decisions", new { version, action = "clear", reasonCode = "no_hits_reviewed" });
        Assert.Equal("CHECK_STALE", (await stale.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        (await c.PostAsJsonAsync($"/api/intake/{id}/recheck", new { version })).EnsureSuccessStatusCode();
        var changed = await c.PostAsJsonAsync($"/api/intake/{id}/decisions", new { version, action = "clear", reasonCode = "no_hits_reviewed" });
        Assert.Equal("REQUEST_CHANGED", (await changed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Information_request_allows_correction_recheck_and_clear_but_fixed_conflict_is_immutable()
    {
        await using var f = Factory(); using var c = Client(f); var id = await Receive(c,"missing-opponent");
        (await c.PostAsJsonAsync($"/api/intake/{id}/decisions", new { version = await Version(c,id), action = "request_information", reasonCode = "requires_information" })).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync($"/api/intake/{id}/parties", new { version = await Version(c,id), clientId = "neulbom", opponentId = "saebit", matterId = (string?)null })).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync($"/api/intake/{id}/decisions", new { version = await Version(c,id), action = "clear", reasonCode = "no_hits_reviewed" })).EnsureSuccessStatusCode();
        var fixedId = await Receive(c,"same-matter-opponent");
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync($"/api/intake/{fixedId}/parties", new { version = await Version(c,fixedId), clientId = "neulbom", opponentId = "saebit" })).StatusCode);
    }

    [Theory]
    [InlineData("former-client")]
    [InlineData("past-consultation")]
    public async Task Prior_history_needs_explicit_history_reason_and_is_redacted_after_assignment(string sample)
    {
        await using var f = Factory(); using var c = Client(f); var id = await Receive(c,sample);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync($"/api/intake/{id}/decisions", new { version = await Version(c,id), action = "clear", reasonCode = "no_hits_reviewed" })).StatusCode);
        (await c.PostAsJsonAsync($"/api/intake/{id}/decisions", new { version = await Version(c,id), action = "clear", reasonCode = "prior_history_reviewed" })).EnsureSuccessStatusCode();
        using var lawyer = Client(f,"lawyer"); var text = await lawyer.GetStringAsync($"/api/intake/{id}");
        Assert.DoesNotContain("PRIOR_CONSULTATION",text); Assert.DoesNotContain("FORMER_RELATIONSHIP",text);
        var d = JsonDocument.Parse(text).RootElement;
        var parties=d.GetProperty("partyOptions").EnumerateArray().ToArray();
        Assert.Contains(parties,p=>p.GetProperty("name").GetString()=="늘봄상사");
        Assert.DoesNotContain(parties,p=>p.GetProperty("name").GetString()=="김민수");
        Assert.All(parties,p=>Assert.Empty(p.GetProperty("emails").EnumerateArray()));
        Assert.Null(d.GetProperty("request").GetProperty("scenarioId").GetString());
        var visible=d.GetProperty("input").GetProperty("subject").GetString()+d.GetProperty("input").GetProperty("body").GetString();
        foreach(var hidden in new[]{"과거","상담","자문","이력"}) Assert.DoesNotContain(hidden,visible);
        var list=await Read(await lawyer.GetAsync("/api/intake"));
        Assert.Null(list.GetProperty("requests")[0].GetProperty("scenarioId").GetString());
        Assert.Empty(d.GetProperty("findings").EnumerateArray());
        Assert.All(d.GetProperty("events").EnumerateArray(), e => Assert.Contains(e.GetProperty("kind").GetString(),new[]{"assigned","completed"}));
    }

    [Fact]
    public async Task Roles_scope_lists_details_actions_notices_and_completion()
    {
        await using var f = Factory(); using var c = Client(f); using var lawyer = Client(f,"lawyer"); using var admin = Client(f,"admin");
        var held = await Receive(c,"same-matter-opponent"); var assigned = await Receive(c,"adverse-documents");
        Assert.Equal(HttpStatusCode.NotFound,(await lawyer.GetAsync($"/api/intake/{held}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await admin.GetAsync($"/api/intake/{assigned}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await lawyer.GetAsync("/api/intake/registry")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await lawyer.PostAsJsonAsync($"/api/intake/{held}/recheck",new {version=1})).StatusCode);
        Assert.Single((await Read(await lawyer.GetAsync("/api/intake"))).GetProperty("requests").EnumerateArray());
        Assert.Empty((await Read(await admin.GetAsync("/api/intake"))).GetProperty("requests").EnumerateArray());
        var notices=(await Read(await c.GetAsync("/api/intake"))).GetProperty("notices"); var notice=notices[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound,(await lawyer.PostAsync($"/api/intake/notices/{notice}/read",null)).StatusCode);
        (await c.PostAsync($"/api/intake/notices/{notice}/read",null)).EnsureSuccessStatusCode();
        Assert.Equal("ConflictHold",(await Read(await c.GetAsync($"/api/intake/{held}"))).GetProperty("status").GetString());
        (await lawyer.PostAsJsonAsync($"/api/intake/{assigned}/complete",new {version=await Version(lawyer,assigned)})).EnsureSuccessStatusCode();
        Assert.Equal("Completed",(await Read(await lawyer.GetAsync($"/api/intake/{assigned}"))).GetProperty("status").GetString());
        (await c.PostAsJsonAsync($"/api/intake/{held}/decisions",new {version=await Version(c,held),action="decline",reasonCode="representation_restricted"})).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Arbitrary_mail_unknown_samples_and_unknown_roles_are_rejected()
    {
        await using var f = Factory(); using var c = Client(f); using var unknown = Client(f,"visitor");
        Assert.Equal(HttpStatusCode.Forbidden,(await unknown.GetAsync("/api/intake")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/intake/samples/new-clear",new {body="실제 메일"})).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await c.PostAsync("/api/intake/samples/no-such-sample",null)).StatusCode);
        await using var db=pg.CreateDb(); Assert.Empty(await db.Set<IntakeRequest>().ToListAsync());
    }

    [Fact]
    public async Task Partner_sees_actual_matched_party_record_and_basis()
    {
        await using var f=Factory(); using var c=Client(f);
        var id=await Receive(c,"past-consultation");
        var d=await Read(await c.GetAsync($"/api/intake/{id}")); var finding=d.GetProperty("findings")[0];
        Assert.Equal("nuri",finding.GetProperty("partyId").GetString());
        Assert.Contains("consult-1",finding.GetProperty("recordTitle").GetString());
        Assert.Contains("당사자",finding.GetProperty("matchBasis").GetString());
    }

    [Fact]
    public async Task Ambiguous_identity_requires_the_fixed_corroborating_record()
    {
        await using var f=Factory();using var c=Client(f);var id=await Receive(c,"ambiguous-name");
        var version=await Version(c,id);
        var wrong=await c.PostAsJsonAsync($"/api/intake/{id}/parties",new{version,clientId="kim-2",opponentId="saebit",matterId=(string?)null});
        Assert.Equal(HttpStatusCode.BadRequest,wrong.StatusCode);
        Assert.Equal(version,await Version(c,id));
        var d=await Read(await c.GetAsync($"/api/intake/{id}"));
        Assert.Equal("kim-1",d.GetProperty("correction").GetProperty("identityEvidence").GetProperty("partyId").GetString());
        (await c.PostAsJsonAsync($"/api/intake/{id}/parties",new{version,clientId="kim-1",opponentId="saebit",matterId=(string?)null})).EnsureSuccessStatusCode();
        Assert.Equal("NeedsReview",(await Read(await c.GetAsync($"/api/intake/{id}"))).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Demo_reset_removes_intake_and_restores_registry_without_touching_real_runs()
    {
        await using var f=Factory(); using var c=Client(f); await Receive(c);
        var (run,_) = await AiSeed.RunWithEvidenceAsync(pg);
        await using var db=pg.CreateDb(); await new DemoSeeder(db,TimeProvider.System).ResetAsync();
        Assert.Empty(await db.Set<IntakeRequest>().AsNoTracking().ToListAsync());
        Assert.Empty(await db.Set<IntakeNotice>().AsNoTracking().ToListAsync());
        Assert.Empty(await db.Set<IntakeEvent>().AsNoTracking().ToListAsync());
        Assert.Single(await db.Set<IntakeRegistry>().AsNoTracking().ToListAsync());
        Assert.True(await db.WorkflowRuns.AnyAsync(r=>r.Id==run.Id));
    }
}
