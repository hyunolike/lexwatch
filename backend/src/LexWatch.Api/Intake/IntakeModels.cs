using System.Text.Json;
using System.Text.Json.Serialization;

namespace LexWatch.Api.Intake;

public enum IntakeStatus { NeedsInformation, NeedsReview, ConflictHold, Assigned, Declined, Completed }
public enum IntakeKind { NewRequest, ExistingCorrespondence, Unclear }
public enum IntakePartyRole { Client, Opponent, OpposingCounsel }

public record IntakeParty(string Id, string Name, string[] Emails, string[] Aliases);
public record IntakeMatter(string Id, string Title, string Owner, bool IsOpen);
public record IntakeRelationship(string MatterId, string PartyId, IntakePartyRole Role);
public record IntakeConsultation(string Id, string PartyId, string Summary);
public record IntakeRegistryData(IntakeParty[] Parties, IntakeMatter[] Matters, IntakeRelationship[] Relationships, IntakeConsultation[] Consultations);
public record IntakeInput(string Sender, string Subject, string Body, IntakeKind Kind, string? ClientId, string? OpponentId, string? MatterId = null, string? ClaimedName = null, bool IdentityConfirmed = false);
public record IntakeFinding(string Code, string Summary, string? PartyId = null, string? MatterId = null, bool BlocksClear = false, string? RecordTitle = null, string? MatchBasis = null);
public record IntakeCheck(IntakeStatus Status, IntakeFinding[] Findings, string? Owner = null);
public record IntakeIdentityEvidence(string PartyId, string Note);
public record IntakeSample(string Id, string Title, IntakeInput Input, string[] ClientOptions, string[] OpponentOptions, string[] MatterOptions, IntakeIdentityEvidence? IdentityEvidence = null);

public static class IntakeJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
    public static string Write<T>(T value) => JsonSerializer.Serialize(value, Options);
    public static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, Options)
        ?? throw new InvalidOperationException("Invalid intake state");
}
