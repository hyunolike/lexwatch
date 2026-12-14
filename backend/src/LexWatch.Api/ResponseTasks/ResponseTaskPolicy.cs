using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using LexWatch.Api.Ai;

namespace LexWatch.Api.ResponseTasks;

public static class ResponseTaskPolicy
{
    private static readonly TimeZoneInfo Kst = TimeZoneInfo.FindSystemTimeZoneById("Asia/Seoul");
    public static readonly object[] Assignees = [
        new { id = "demo-labor", name = "가상 노동 담당자" },
        new { id = "demo-privacy", name = "가상 개인정보 담당자" },
        new { id = "demo-finance", name = "가상 금융 담당자" }];
    public static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), Kst).DateTime);
    public static bool Active(ResponseTaskState state) => state is ResponseTaskState.Todo or ResponseTaskState.InProgress;
    public static string? NoticeKind(ResponseTask task, DateOnly today) => !Active(task.State) || task.DueOn is null ? null
        : task.DueOn < today ? "overdue" : task.DueOn.Value.DayNumber - today.DayNumber <= 7 ? "due_soon" : null;
    public static bool Current(ResponseTaskNotice notice, ResponseTask task, DateOnly today) =>
        notice.InvalidatedAt is null && notice.ReminderCycle == task.ReminderCycle && notice.DueOn == task.DueOn
        && notice.Kind == NoticeKind(task, today);
    public static string DueClass(ResponseTask task, DateOnly today) => !Active(task.State) ? "closed"
        : task.DueOn is null ? "undated" : NoticeKind(task, today) ?? "later";
    public static string Hash<T>(T value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(ResponseTaskJson.Write(value))));
    public static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : EvidenceContent.Normalize(value).Trim();
    public static ResponseTaskFailure Invalid(string field, string message = "입력값을 확인해 주세요.") => new(400, "INVALID_INPUT", message, field);
    public static string? Limited(string? value, int max, string field, bool required = false)
    {
        var text = Text(value);
        if ((required && text is null) || text?.Length > max) throw Invalid(field);
        return text;
    }
    public static DateOnly? Date(string? value, string field)
    {
        if (value is null) return null;
        if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) || date.Year < 1900)
            throw Invalid(field, "날짜는 YYYY-MM-DD 형식으로 입력해 주세요.");
        return date;
    }
    public static TaskFields Fields(string? title, string? description, string? assignee, string? due,
        string? application, string? note, string? evidence)
    {
        assignee = Text(assignee);
        if (assignee is not (null or "demo-labor" or "demo-privacy" or "demo-finance"))
            throw new ResponseTaskFailure(400, "UNKNOWN_ASSIGNEE", "가상 담당자를 선택해 주세요.", "assigneeId");
        var applicationOn = Date(application, "applicationOn");
        note = Limited(note, 1000, "applicationNote");
        evidence = Text(evidence);
        if (applicationOn is not null && (note is null || evidence is null)) throw Invalid("applicationOn", "적용일 확인 메모와 근거가 필요합니다.");
        if (applicationOn is null && (note is not null || evidence is not null)) throw Invalid("applicationOn", "적용일 미확인 상태에서는 확인 메모와 근거를 비워 주세요.");
        return new(Limited(title, 160, "title", true)!, Limited(description, 2000, "description") ?? "", assignee,
            Date(due, "dueOn"), applicationOn, note, evidence is null ? null : EvidenceContent.Key(evidence));
    }
    public static ResponseTaskState Transition(ResponseTaskState before, TaskTransition request)
    {
        if (!Enum.TryParse<ResponseTaskState>(request.State, false, out var after) || !Enum.IsDefined(after) || request.State != after.ToString()) throw Invalid("state");
        if (before == after) throw new ResponseTaskFailure(409, "NO_CHANGE", "변경된 상태가 없습니다.");
        if (!Active(before) && after != ResponseTaskState.Todo) throw new ResponseTaskFailure(409, "INVALID_TRANSITION", "먼저 업무를 재개해 주세요.");
        if (after is ResponseTaskState.Cancelled or ResponseTaskState.Todo)
            Limited(request.Reason, 1000, "reason", true);
        var note = Limited(request.CompletionNote, 1000, "completionNote");
        var url = Limited(request.CompletionUrl, 2000, "completionUrl");
        if (url is not null && (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.UserInfo.Length != 0
            || url.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))) throw Invalid("completionUrl", "완료 근거는 HTTPS 링크를 입력해 주세요.");
        if (after == ResponseTaskState.Completed && note is null && url is null) throw Invalid("completionNote", "완료 메모 또는 근거 링크가 필요합니다.");
        if (after != ResponseTaskState.Completed && (note is not null || url is not null)) throw Invalid("completionNote");
        return after;
    }
    public static TaskFields Fields(ResponseTask task) => new(task.Title, task.Description, task.AssigneeId, task.DueOn, task.ApplicationOn, task.ApplicationNote, task.ApplicationEvidenceId);
    public static void Apply(ResponseTask task, TaskFields fields) =>
        (task.Title, task.Description, task.AssigneeId, task.DueOn, task.ApplicationOn, task.ApplicationNote, task.ApplicationEvidenceId) =
        (fields.Title, fields.Description, fields.AssigneeId, fields.DueOn, fields.ApplicationOn, fields.ApplicationNote, fields.ApplicationEvidenceId);
}
