using System.Text.Json;

namespace LexWatch.Api.ResponseTasks;

public enum ResponseTaskState { Todo, InProgress, Completed, Cancelled }

public class ResponseTask
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid GroupReviewId { get; set; }
    public Guid RequestId { get; set; }
    public string RequestHash { get; set; } = "";
    public string CreatedBy { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string? AssigneeId { get; set; }
    public DateOnly? DueOn { get; set; }
    public DateOnly? ApplicationOn { get; set; }
    public string? ApplicationNote { get; set; }
    public string? ApplicationEvidenceId { get; set; }
    public ResponseTaskState State { get; set; }
    public string? CompletionNote { get; set; }
    public string? CompletionUrl { get; set; }
    public int DraftVersion { get; set; }
    public string EvidenceJson { get; set; } = "[]";
    public int ReminderCycle { get; set; } = 1;
    public int EventSequence { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public uint Version { get; set; }
}

public class ResponseTaskEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskId { get; set; }
    public int Sequence { get; set; }
    public string Kind { get; set; } = "";
    public string? BeforeJson { get; set; }
    public string AfterJson { get; set; } = "{}";
    public string? Reason { get; set; }
    public string ActorRole { get; set; } = "";
    public DateTimeOffset At { get; set; }
}

public class ResponseTaskNotice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskId { get; set; }
    public DateOnly DueOn { get; set; }
    public int ReminderCycle { get; set; }
    public string Kind { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
    public DateTimeOffset? InvalidatedAt { get; set; }
}

public record TaskCreate(Guid RequestId, Guid ReviewId, int DraftVersion, string? ContextVersion,
    string? Title, string? Description, string? AssigneeId, string? DueOn, string? ApplicationOn,
    string? ApplicationNote, string? ApplicationEvidenceId, string[]? EvidenceIds);
public record TaskUpdate(uint Version, string? Title, string? Description, string? AssigneeId,
    string? DueOn, string? ApplicationOn, string? ApplicationNote, string? ApplicationEvidenceId, string? Reason);
public record TaskTransition(uint Version, string? State, string? Reason, string? CompletionNote, string? CompletionUrl);
public record TaskFields(string Title, string Description, string? AssigneeId, DateOnly? DueOn,
    DateOnly? ApplicationOn, string? ApplicationNote, string? ApplicationEvidenceId);
public record TaskSource(string Id, string Kind, string Title, string Body, string? SourceUrl,
    DateTimeOffset FetchedAt, string BodySha256, bool IsReplay);
public record TaskContext(Guid ReviewId, int DraftVersion, string ContextVersion, string LawName,
    string GroupCode, DateOnly? EffectiveDate, bool IsReplay, string[] Sentences, TaskSource[] Evidence);
public record ReminderResult(int Checked, int Created, int Invalidated, bool Completed);
public sealed class ResponseTaskFailure(int status, string code, string message, string? field = null) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
    public string? Field { get; } = field;
}

public static class ResponseTaskJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public static string Write<T>(T value) => JsonSerializer.Serialize(value, Options);
}
