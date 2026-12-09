using LexWatch.Api.Intake;
using System.Text.Json.Serialization;

namespace LexWatch.Api.MailTrial;

public sealed partial class MailTrialSession
{
    [JsonIgnore] internal Dictionary<Guid,MailTrialRun> Runs {get;}=[];
    [JsonIgnore] internal List<IntakeNoticeDto> Notices {get;}=[];
    partial void ClearRuns() {Runs.Clear();Notices.Clear();}
}

internal sealed class MailTrialRun(Guid requestId,IntakeSample sample,MailTrialMessage message,DateTimeOffset now)
{
    public Guid Id {get;}=Guid.NewGuid();
    public Guid RequestId {get;}=requestId;
    public IntakeSample Sample {get;}=sample;
    public MailTrialMessage Message {get;}=message;
    public string MailState {get;set;}="Sending";
    public string? SentId {get;set;}
    public DateTimeOffset CreatedAt {get;}=now;
    public DateTimeOffset? CheckedAt {get;set;}
    public bool Checking {get;set;}
    public MailTrialFailure? Error {get;set;}
    public int? Remaining {get;set;}
    public IntakeInput Input {get;set;}=sample.Input;
    public IntakeCheck? Check {get;set;}
    public IntakeStatus Status {get;set;}
    public string? Owner {get;set;}
    public uint Version {get;set;}=1;
    public DateTimeOffset UpdatedAt {get;set;}=now;
    public List<IntakeEventDto> Events {get;}=[];
}
