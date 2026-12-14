using System.Data;
using System.Text;
using System.Text.Json;
using LexWatch.Api.Ai;
using LexWatch.Api.Data;
using LexWatch.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace LexWatch.Api.ResponseTasks;

public class ResponseTaskService(LexWatchDb db, TimeProvider time, ResponseTaskReminders reminders)
{
    private static ResponseTaskFailure Missing() => new(404, "NOT_FOUND", "업무 또는 검토를 찾을 수 없습니다. 초기화됐다면 목록을 다시 열어 주세요.");
    public static bool CanWrite(string role) => role is "lawyer" or "partner";
    public static void RequireWrite(string role)
    { if (!CanWrite(role)) throw new ResponseTaskFailure(403, "FORBIDDEN", "변호사 또는 파트너 역할에서 처리해 주세요."); }

    private async Task<T> Read<T>(Func<Task<T>> read, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
        var result = await read();
        await tx.CommitAsync(ct);
        return result;
    }

    public Task<TaskContext> Context(Guid reviewId, CancellationToken ct) => Read(() => LoadContext(reviewId, ct), ct);
    private async Task<TaskContext> LoadContext(Guid id, CancellationToken ct)
    {
        var review = await db.GroupReviews.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw Missing();
        if (review.Status is not (ReviewStatus.Approved or ReviewStatus.Notified))
            throw new ResponseTaskFailure(409, "REVIEW_NOT_APPROVED", "최종 승인된 검토에서 업무를 만들어 주세요.");
        if (await db.StepRuns.AnyAsync(s => s.GroupReviewId == id && s.Step != "notify" &&
            (s.Status == StepStatus.Pending || s.Status == StepStatus.Running || s.Status == StepStatus.RetryScheduled), ct))
            throw new ResponseTaskFailure(409, "ANALYSIS_IN_PROGRESS", "이 검토의 분석과 검사가 끝난 뒤 다시 시도해 주세요.");
        var draft = await db.MemoDrafts.AsNoTracking().Where(d => d.GroupReviewId == id).OrderByDescending(d => d.Version).FirstOrDefaultAsync(ct)
            ?? throw new ResponseTaskFailure(409, "NO_DRAFT", "승인된 초안이 없습니다.");
        var run = await db.WorkflowRuns.AsNoTracking().SingleAsync(r => r.Id == review.RunId, ct);
        var law = await db.LawChanges.AsNoTracking().SingleAsync(l => l.Id == run.LawChangeId, ct);
        var rows = await db.Evidence.AsNoTracking().Where(e => e.RunId == run.Id && (e.Kind == "law" || e.Kind == "oldnew"))
            .OrderBy(e => e.EvidenceId).ToListAsync(ct);
        var sources = rows.Select(e =>
        {
            var source = EvidenceContent.Read(e);
            var body = EvidenceContent.Text(e);
            return new TaskSource(EvidenceContent.Key(e.EvidenceId), e.Kind, e.Title, body, source.Source_url, e.FetchedAt,
                EvidenceContent.Digest(body), run.IsReplay);
        }).Where(e => !string.IsNullOrWhiteSpace(e.Body)).ToArray();
        if (sources.Length == 0) throw new ResponseTaskFailure(409, "EVIDENCE_REQUIRED", "본문이 있는 법령 근거를 확보한 뒤 업무를 만들어 주세요.");
        var sentences = (JsonSerializer.Deserialize<List<MemoSentenceDto>>(draft.SentencesJson, AiMapping.Json) ?? []).Select(s => s.Sentence).ToArray();
        var hash = ResponseTaskPolicy.Hash(new { review.Id, draft.Version, law.EffectiveDate, run.IsReplay, sentences, sources });
        return new(id, draft.Version, hash, law.LawName, review.GroupCode, law.EffectiveDate, run.IsReplay, sentences, sources);
    }

    public Task<object> Sources(string? group, int offset, int limit, CancellationToken ct) => Read<object>(async () =>
    {
        ValidateQuery(group, offset, limit, 50);
        var query = from review in db.GroupReviews.AsNoTracking()
                    join run in db.WorkflowRuns on review.RunId equals run.Id
                    join law in db.LawChanges on run.LawChangeId equals law.Id
                    where review.Status == ReviewStatus.Approved || review.Status == ReviewStatus.Notified
                    select new { review.Id, review.GroupCode, law.LawName, law.EffectiveDate, run.IsReplay,
                        ApprovedAt = db.Approvals.Where(a => a.GroupReviewId == review.Id && (a.Decision == "approve" || a.Decision == "confirm"))
                            .Max(a => (DateTimeOffset?)a.DecidedAt) ?? run.CreatedAt };
        if (group is not null) query = query.Where(x => x.GroupCode == group);
        return new { total = await query.CountAsync(ct), sources = await query.OrderByDescending(x => x.ApprovedAt).ThenBy(x => x.Id).Skip(offset).Take(limit).ToListAsync(ct) };
    }, ct);

    public async Task<object> Create(TaskCreate request, string role, CancellationToken ct)
    {
        RequireWrite(role);
        if (request.RequestId == Guid.Empty || request.ReviewId == Guid.Empty || request.DraftVersion < 1 || request.ContextVersion?.Length != 64)
            throw ResponseTaskPolicy.Invalid("requestId");
        var fields = ResponseTaskPolicy.Fields(request.Title, request.Description, request.AssigneeId, request.DueOn,
            request.ApplicationOn, request.ApplicationNote, request.ApplicationEvidenceId);
        var evidenceIds = (request.EvidenceIds ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => EvidenceContent.Key(x.Trim()))
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        if (evidenceIds.Length is < 1 or > 5) throw new ResponseTaskFailure(400, "EVIDENCE_REQUIRED", "근거를 1~5개 선택해 주세요.", "evidenceIds");
        var hash = ResponseTaskPolicy.Hash(new { role, request.ReviewId, request.DraftVersion, request.ContextVersion, fields, evidenceIds });
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await ResponseTaskStorage.Lock(db, ct);
        var previous = await db.ResponseTasks.AsNoTracking().SingleOrDefaultAsync(t => t.RequestId == request.RequestId, ct);
        if (previous is not null)
        {
            if (previous.RequestHash != hash) throw new ResponseTaskFailure(409, "CREATE_REQUEST_CONFLICT", "기존 제출과 내용이 다릅니다. 이전 제출 결과를 먼저 확인해 주세요.");
            await tx.CommitAsync(ct);
            return new { id = previous.Id, created = false };
        }
        var context = await LoadContext(request.ReviewId, ct);
        if (request.DraftVersion != context.DraftVersion || request.ContextVersion != context.ContextVersion)
            throw new ResponseTaskFailure(409, "SOURCE_CHANGED", "검토 자료가 변경됐습니다. 근거를 다시 확인해 주세요.");
        if (evidenceIds.Any(id => !context.Evidence.Any(e => e.Id == id)))
            throw new ResponseTaskFailure(400, "EVIDENCE_INVALID", "이 검토의 본문 근거를 선택해 주세요.", "evidenceIds");
        ValidateApplication(fields, evidenceIds);
        var snapshot = ResponseTaskJson.Write(context.Evidence.Where(e => evidenceIds.Contains(e.Id)).ToArray());
        if (Encoding.UTF8.GetByteCount(snapshot) > 128 * 1024)
            throw new ResponseTaskFailure(400, "EVIDENCE_TOO_LARGE", "선택한 근거가 너무 큽니다. 선택 범위를 줄여 주세요.");
        var task = new ResponseTask { GroupReviewId = request.ReviewId, RequestId = request.RequestId, RequestHash = hash,
            CreatedBy = role, DraftVersion = context.DraftVersion, EvidenceJson = snapshot, CreatedAt = time.GetUtcNow(), UpdatedAt = time.GetUtcNow() };
        ResponseTaskPolicy.Apply(task, fields);
        db.ResponseTasks.Add(task);
        AddEvent(task, "created", null, null, role);
        await reminders.Reconcile(task, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new { id = task.Id, created = true };
    }

    public async Task<object> Update(Guid id, TaskUpdate request, string role, CancellationToken ct)
    {
        RequireWrite(role);
        var fields = ResponseTaskPolicy.Fields(request.Title, request.Description, request.AssigneeId, request.DueOn,
            request.ApplicationOn, request.ApplicationNote, request.ApplicationEvidenceId);
        var reason = ResponseTaskPolicy.Limited(request.Reason, 1000, "reason");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await ResponseTaskStorage.Lock(db, ct);
        var task = await ForChange(id, request.Version, ct);
        if (!ResponseTaskPolicy.Active(task.State)) throw new ResponseTaskFailure(409, "TASK_CLOSED", "업무를 재개한 뒤 수정해 주세요.");
        var sources = JsonSerializer.Deserialize<TaskSource[]>(task.EvidenceJson, ResponseTaskJson.Options)!;
        ValidateApplication(fields, sources.Select(e => e.Id));
        if (task.ApplicationOn is not null && fields.ApplicationOn is null && reason is null)
            throw ResponseTaskPolicy.Invalid("reason", "적용일 확인을 취소하는 사유가 필요합니다.");
        if (ResponseTaskPolicy.Fields(task) == fields) throw new ResponseTaskFailure(409, "NO_CHANGE", "변경된 내용이 없습니다.");
        var before = Snapshot(task);
        if (task.DueOn != fields.DueOn) task.ReminderCycle++;
        ResponseTaskPolicy.Apply(task, fields);
        AddEvent(task, "updated", before, reason, role);
        await reminders.Reconcile(task, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new { id, version = task.Version };
    }

    public async Task<object> Transition(Guid id, TaskTransition request, string role, CancellationToken ct)
    {
        RequireWrite(role);
        var reason = ResponseTaskPolicy.Limited(request.Reason, 1000, "reason");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await ResponseTaskStorage.Lock(db, ct);
        var task = await ForChange(id, request.Version, ct);
        var after = ResponseTaskPolicy.Transition(task.State, request);
        var before = Snapshot(task);
        if (!ResponseTaskPolicy.Active(task.State)) task.ReminderCycle++;
        task.State = after;
        task.CompletionNote = after == ResponseTaskState.Completed ? ResponseTaskPolicy.Text(request.CompletionNote) : null;
        task.CompletionUrl = after == ResponseTaskState.Completed ? ResponseTaskPolicy.Text(request.CompletionUrl) : null;
        task.CompletedAt = after == ResponseTaskState.Completed ? time.GetUtcNow() : null;
        AddEvent(task, "state_changed", before, reason, role);
        await reminders.Reconcile(task, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new { id, version = task.Version };
    }

    private async Task<ResponseTask> ForChange(Guid id, uint version, CancellationToken ct)
    {
        var task = await db.ResponseTasks.SingleOrDefaultAsync(t => t.Id == id, ct) ?? throw Missing();
        if (version == 0 || task.Version != version) throw new ResponseTaskFailure(409, "TASK_CHANGED", "다른 변경이 저장됐습니다. 최신 업무를 확인한 뒤 다시 저장해 주세요.");
        return task;
    }
    private static void ValidateApplication(TaskFields fields, IEnumerable<string> evidenceIds)
    {
        if (fields.ApplicationEvidenceId is not null && !evidenceIds.Contains(fields.ApplicationEvidenceId))
            throw new ResponseTaskFailure(400, "EVIDENCE_INVALID", "선택한 업무 근거에서 적용일 근거를 골라 주세요.", "applicationEvidenceId");
    }
    private static string Snapshot(ResponseTask task) => ResponseTaskJson.Write(new
    {
        task.Title, task.Description, task.AssigneeId, task.DueOn, task.ApplicationOn, task.ApplicationNote,
        task.ApplicationEvidenceId, state = task.State.ToString(), task.CompletionNote, task.CompletionUrl, task.CompletedAt
    });
    private void AddEvent(ResponseTask task, string kind, string? before, string? reason, string role)
    {
        task.UpdatedAt = time.GetUtcNow();
        db.ResponseTaskEvents.Add(new() { TaskId = task.Id, Sequence = ++task.EventSequence, Kind = kind,
            BeforeJson = before, AfterJson = Snapshot(task), Reason = reason, ActorRole = role, At = task.UpdatedAt });
    }

    private IQueryable<TaskRow> Rows() => from task in db.ResponseTasks.AsNoTracking()
        join review in db.GroupReviews on task.GroupReviewId equals review.Id
        join run in db.WorkflowRuns on review.RunId equals run.Id
        join law in db.LawChanges on run.LawChangeId equals law.Id
        select new TaskRow { Task = task, LawName = law.LawName, GroupCode = review.GroupCode, EffectiveDate = law.EffectiveDate, IsReplay = run.IsReplay };
    private sealed class TaskRow
    {
        public ResponseTask Task { get; set; } = null!;
        public string LawName { get; set; } = "";
        public string GroupCode { get; set; } = "";
        public DateOnly? EffectiveDate { get; set; }
        public bool IsReplay { get; set; }
    }
    private static object View(TaskRow row, DateOnly today, string role) => new
    {
        row.Task.Id, reviewId = row.Task.GroupReviewId, row.LawName, row.GroupCode, row.EffectiveDate, row.IsReplay,
        row.Task.Title, row.Task.Description, row.Task.AssigneeId, row.Task.DueOn, row.Task.ApplicationOn, row.Task.ApplicationNote,
        row.Task.ApplicationEvidenceId, state = row.Task.State.ToString(), row.Task.CompletionNote, row.Task.CompletionUrl,
        row.Task.CompletedAt, row.Task.DraftVersion, row.Task.CreatedAt, row.Task.UpdatedAt, row.Task.Version,
        dueClass = ResponseTaskPolicy.DueClass(row.Task, today), canWrite = CanWrite(role)
    };
    public Task<object> List(Guid? reviewId, string? group, string? state, string due, int offset, int limit, string role, CancellationToken ct) => Read<object>(async () =>
    {
        ValidateQuery(group, offset, limit, 100);
        var today = ResponseTaskPolicy.Today(time);
        var query = Rows();
        if (reviewId is not null) query = query.Where(x => x.Task.GroupReviewId == reviewId);
        if (group is not null) query = query.Where(x => x.GroupCode == group);
        if (state is not null)
        {
            if (!Enum.TryParse<ResponseTaskState>(state, out var parsed) || !Enum.IsDefined(parsed) || state != parsed.ToString()) throw ResponseTaskPolicy.Invalid("state");
            query = query.Where(x => x.Task.State == parsed);
        }
        if (due != "all")
        {
            query = query.Where(x => x.Task.State == ResponseTaskState.Todo || x.Task.State == ResponseTaskState.InProgress);
            query = due switch
            {
                "undated" => query.Where(x => x.Task.DueOn == null),
                "overdue" => query.Where(x => x.Task.DueOn < today),
                "soon" => query.Where(x => x.Task.DueOn >= today && x.Task.DueOn <= today.AddDays(7)),
                _ => throw ResponseTaskPolicy.Invalid("due")
            };
        }
        var total = await query.CountAsync(ct);
        var rows = await query.OrderBy(x => x.Task.State == ResponseTaskState.Completed || x.Task.State == ResponseTaskState.Cancelled)
            .ThenBy(x => x.Task.DueOn == null).ThenBy(x => x.Task.DueOn).ThenBy(x => x.Task.CreatedAt).ThenBy(x => x.Task.Id)
            .Skip(offset).Take(limit).ToListAsync(ct);
        var ids = rows.Select(x => x.Task.Id).ToArray();
        var notices = await db.ResponseTaskNotices.AsNoTracking().Where(n => ids.Contains(n.TaskId) && n.InvalidatedAt == null).ToListAsync(ct);
        var tasks = rows.ToDictionary(r => r.Task.Id, r => r.Task);
        return new { today, total, tasks = rows.Select(r => View(r, today, role)), notices = notices.Where(n => ResponseTaskPolicy.Current(n, tasks[n.TaskId], today)).Select(NoticeView) };
    }, ct);

    public Task<object> Detail(Guid id, string role, CancellationToken ct) => Read<object>(async () =>
    {
        var row = await Rows().SingleOrDefaultAsync(r => r.Task.Id == id, ct) ?? throw Missing();
        var today = ResponseTaskPolicy.Today(time);
        var events = await db.ResponseTaskEvents.AsNoTracking().Where(e => e.TaskId == id).OrderBy(e => e.Sequence).ToListAsync(ct);
        var notices = await db.ResponseTaskNotices.AsNoTracking().Where(n => n.TaskId == id && n.InvalidatedAt == null).ToListAsync(ct);
        return new { today, task = View(row, today, role), evidence = JsonSerializer.Deserialize<TaskSource[]>(row.Task.EvidenceJson, ResponseTaskJson.Options),
            events = events.Select(e => new { e.Id, e.Sequence, e.Kind, before = Parse(e.BeforeJson), after = Parse(e.AfterJson), e.Reason, e.ActorRole, e.At }),
            notices = notices.Where(n => ResponseTaskPolicy.Current(n, row.Task, today)).Select(NoticeView) };
    }, ct);
    private static object NoticeView(ResponseTaskNotice n) => new { n.Id, n.TaskId, n.DueOn, n.Kind, n.CreatedAt, n.ReadAt };
    private static JsonElement? Parse(string? value) => value is null ? null : JsonSerializer.Deserialize<JsonElement>(value);
    public async Task ReadNotice(Guid id, string role, CancellationToken ct)
    {
        RequireWrite(role);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await ResponseTaskStorage.Lock(db, ct);
        var notice = await db.ResponseTaskNotices.SingleOrDefaultAsync(n => n.Id == id, ct) ?? throw Missing();
        var task = await db.ResponseTasks.AsNoTracking().SingleAsync(t => t.Id == notice.TaskId, ct);
        if (!ResponseTaskPolicy.Current(notice, task, ResponseTaskPolicy.Today(time))) throw Missing();
        notice.ReadAt ??= time.GetUtcNow();
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
    private static void ValidateQuery(string? group, int offset, int limit, int max)
    {
        if (group is not (null or "labor" or "privacy" or "finance")) throw ResponseTaskPolicy.Invalid("group");
        if (offset < 0 || limit < 1 || limit > max) throw ResponseTaskPolicy.Invalid("limit");
    }
}
