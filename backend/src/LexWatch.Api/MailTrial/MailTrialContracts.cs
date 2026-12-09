using LexWatch.Api.Intake;
using System.Text.Json.Serialization;

namespace LexWatch.Api.MailTrial;

public record MailTrialPreview(string ScenarioId,string Title,string Subject,string Body);
public record MailTrialRunDto(Guid Id,Guid RequestId,string ScenarioId,string Title,string MailState,DateTimeOffset CreatedAt,
    DateTimeOffset? CheckedAt,string? ErrorCode,string? ErrorMessage,int? RemainingAttempts,IntakeDetail? Intake);
public record MailTrialList(MailTrialRunDto[] Runs,IntakeNoticeDto[] Notices);
public record MailTrialSessionDto(string Email,string Csrf,DateTimeOffset ExpiresAt,int RemainingAttempts,MailTrialPreview[] Samples);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record MailTrialSend(Guid RequestId,string ScenarioId);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record MailTrialDecision(uint Version,string Action,string ReasonCode);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record MailTrialParties(uint Version,string? ClientId,string? OpponentId,string? MatterId);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record MailTrialVersion(uint Version);
