namespace LexWatch.Api.Intake;

public record IntakeReceipt(Guid Id, string Status, bool Created);
public record IntakeSummary(Guid Id,string? ScenarioId,string Subject,string Status,string? Owner,uint Version,DateTimeOffset UpdatedAt);
public record IntakeNoticeDto(Guid Id,Guid RequestId,string Kind,DateTimeOffset CreatedAt,DateTimeOffset? ReadAt);
public record IntakeList(IntakeSummary[] Requests,IntakeNoticeDto[] Notices,bool SampleMode=true);
public record IntakeEventDto(string Kind,string? ReasonCode,string ActorRole,DateTimeOffset At);
public record IntakeDetail(IntakeSummary Request,IntakeInput Input,IntakeFinding[] Findings,IntakeEventDto[] Events,IntakeParty[] PartyOptions,IntakeSample? Correction,string[] Actions,string? ClearReason)
{
    public Guid Id => Request.Id;
    public uint Version => Request.Version;
    public string Status => Request.Status;
}
public record IntakeVersion(uint Version);
public record IntakeParties(uint Version,string? ClientId,string? OpponentId,string? MatterId);
public record IntakeDecision(uint Version,string Action,string ReasonCode);
public sealed class IntakeFailure(int status,string code,string message) : Exception(message)
{ public int Status {get;}=status; public string Code {get;}=code; }
