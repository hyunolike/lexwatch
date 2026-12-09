using LexWatch.Api.Intake;

namespace LexWatch.Tests;

public class IntakePolicyTests
{
    [Theory]
    [InlineData(IntakePartyRole.Client)]
    [InlineData(IntakePartyRole.Opponent)]
    public void Former_relationships_on_requester_are_reviewed_and_attributed_to_actual_party(IntakePartyRole role)
    {
        var registry=IntakeSamples.Registry;
        registry=registry with {Relationships=[..registry.Relationships,new("old-1","neulbom",role)]};
        var check=IntakePolicy.Check(IntakeSamples.Find("new-clear")!.Input,registry);
        Assert.Equal(IntakeStatus.ConflictHold,check.Status);
        Assert.Contains(check.Findings,f=>f.Code=="FORMER_RELATIONSHIP" && f.PartyId=="neulbom" && f.MatterId=="old-1");
        Assert.DoesNotContain(check.Findings,f=>f.PartyId=="saebit");
    }

    [Fact]
    public void New_request_is_not_owned_until_reviewer_assigns_it()
    {
        Assert.Null(IntakePolicy.Check(IntakeSamples.Find("new-clear")!.Input,IntakeSamples.Registry).Owner);
    }
    [Theory]
    [InlineData("client-update", IntakeStatus.Assigned)]
    [InlineData("adverse-documents", IntakeStatus.Assigned)]
    [InlineData("new-clear", IntakeStatus.NeedsReview)]
    [InlineData("same-matter-opponent", IntakeStatus.ConflictHold)]
    [InlineData("other-matter-opponent", IntakeStatus.ConflictHold)]
    [InlineData("former-client", IntakeStatus.ConflictHold)]
    [InlineData("past-consultation", IntakeStatus.ConflictHold)]
    [InlineData("ambiguous-name", IntakeStatus.NeedsInformation)]
    [InlineData("missing-opponent", IntakeStatus.NeedsInformation)]
    public void Samples_exercise_distinct_real_relationship_outcomes(string id, IntakeStatus expected)
    {
        var result = IntakePolicy.Check(IntakeSamples.Find(id)!.Input, IntakeSamples.Registry);
        Assert.Equal(expected, result.Status);
    }

    [Fact]
    public void Same_matter_adverse_request_is_blocked_but_correspondence_is_assigned()
    {
        var blocked = IntakePolicy.Check(IntakeSamples.Find("same-matter-opponent")!.Input, IntakeSamples.Registry);
        Assert.Contains(blocked.Findings, f => f.Code == "SAME_MATTER_OPPOSING" && f.BlocksClear);
        var normal = IntakePolicy.Check(IntakeSamples.Find("adverse-documents")!.Input, IntakeSamples.Registry);
        Assert.Equal("labor-lawyer", normal.Owner);
        Assert.Empty(normal.Findings);
    }

    [Fact]
    public void Existing_correspondence_requires_actual_sender_membership()
    {
        var input = IntakeSamples.Find("adverse-documents")!.Input with { Sender = "stranger@unknown.example" };
        Assert.Equal(IntakeStatus.NeedsInformation, IntakePolicy.Check(input, IntakeSamples.Registry).Status);
    }

    [Fact]
    public void Exact_address_normalizes_case_and_whitespace_but_not_provider_aliases()
    {
        var input = IntakeSamples.Find("client-update")!.Input;
        Assert.Equal(IntakeStatus.Assigned, IntakePolicy.Check(input with { Sender = "  " + input.Sender.ToUpperInvariant() + "  " }, IntakeSamples.Registry).Status);
        Assert.Equal(IntakeStatus.NeedsInformation, IntakePolicy.Check(input with { Sender = input.Sender.Replace("@", "+extra@") }, IntakeSamples.Registry).Status);
    }

    [Fact]
    public void Current_client_on_opponent_side_is_checked_even_when_sender_is_new()
    {
        var input = IntakeSamples.Find("new-clear")!.Input with { OpponentId = "hanbit" };
        var result = IntakePolicy.Check(input, IntakeSamples.Registry);
        Assert.Equal(IntakeStatus.ConflictHold, result.Status);
        Assert.Contains(result.Findings, f => f.Code == "CURRENT_CLIENT_ADVERSE" && f.BlocksClear);
    }

    [Fact]
    public void Historical_matches_need_review_but_are_not_automatic_legal_prohibitions()
    {
        foreach (var id in new[] { "former-client", "past-consultation" })
        {
            var result = IntakePolicy.Check(IntakeSamples.Find(id)!.Input, IntakeSamples.Registry);
            Assert.NotEmpty(result.Findings);
            Assert.All(result.Findings, f => Assert.False(f.BlocksClear));
        }
    }

    [Fact]
    public void Missing_or_unknown_parties_never_become_no_hits()
    {
        var input = IntakeSamples.Find("new-clear")!.Input;
        foreach (var changed in new[] { input with { OpponentId = null }, input with { OpponentId = "does-not-exist" }, input with { ClientId = null }, input with { ClientId = input.OpponentId } })
            Assert.Equal(IntakeStatus.NeedsInformation, IntakePolicy.Check(changed, IntakeSamples.Registry).Status);
    }

    [Fact]
    public void Name_or_domain_similarity_does_not_confirm_sender()
    {
        var input = IntakeSamples.Find("new-clear")!.Input with { Sender = "another@neulbom.example" };
        Assert.Equal(IntakeStatus.NeedsInformation, IntakePolicy.Check(input, IntakeSamples.Registry).Status);
    }

    [Fact]
    public void Supplemental_identity_confirmation_rechecks_real_relationships()
    {
        var sample = IntakeSamples.Find("ambiguous-name")!;
        var input = sample.Input with { ClientId = sample.ClientOptions[0], IdentityConfirmed = true };
        Assert.Equal(IntakeStatus.NeedsReview, IntakePolicy.Check(input, IntakeSamples.Registry).Status);
    }

    [Fact]
    public void Registry_data_not_scenario_label_drives_decisions()
    {
        var sample = IntakeSamples.Find("same-matter-opponent")!;
        var empty = IntakeSamples.Registry with { Relationships = [], Consultations = [] };
        Assert.Equal(IntakeStatus.NeedsReview, IntakePolicy.Check(sample.Input, empty).Status);
        var unknown = sample.Input with { Kind = IntakeKind.Unclear };
        Assert.Equal(IntakeStatus.NeedsInformation, IntakePolicy.Check(unknown, IntakeSamples.Registry).Status);
    }
}
