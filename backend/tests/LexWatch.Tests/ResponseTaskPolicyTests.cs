using LexWatch.Api.ResponseTasks;

namespace LexWatch.Tests;

public class ResponseTaskPolicyTests
{
    [Theory]
    [InlineData(-1, "overdue")]
    [InlineData(0, "due_soon")]
    [InlineData(7, "due_soon")]
    [InlineData(8, null)]
    public void Deadline_boundaries(int days, string? expected)
    {
        var today = new DateOnly(2026, 12, 14);
        Assert.Equal(expected, ResponseTaskPolicy.NoticeKind(new() { DueOn = today.AddDays(days) }, today));
        Assert.Null(ResponseTaskPolicy.NoticeKind(new() { DueOn = today.AddDays(days), State = ResponseTaskState.Completed }, today));
    }
    [Fact]
    public void Kst_midnight_and_internal_deadline_are_separate()
    {
        var clock = new FakeTime(DateTimeOffset.Parse("2026-12-14T14:59:59Z"));
        Assert.Equal(new DateOnly(2026, 12, 14), ResponseTaskPolicy.Today(clock));
        clock.Now = clock.Now.AddSeconds(1);
        Assert.Equal(new DateOnly(2026, 12, 15), ResponseTaskPolicy.Today(clock));
        var fields = ResponseTaskPolicy.Fields("검토", "", null, "2026-12-14", "2027-01-01", "부칙 확인", "law:L1:23");
        Assert.True(fields.DueOn < fields.ApplicationOn);
        Assert.Equal("law:L1:제23조", fields.ApplicationEvidenceId);
    }
    [Theory]
    [InlineData("2026-12-14T00:00:00Z")]
    [InlineData("2026-2-1")]
    [InlineData("1899-12-31")]
    [InlineData("2026-02-30")]
    public void Rejects_non_date_or_invalid_date(string value) => Assert.Throws<ResponseTaskFailure>(() => ResponseTaskPolicy.Date(value, "dueOn"));
    [Fact]
    public void Application_requires_both_note_and_selected_evidence()
    {
        Assert.Throws<ResponseTaskFailure>(() => ResponseTaskPolicy.Fields("검토", "", null, null, "2026-12-20", null, "law:L1:23"));
        Assert.Throws<ResponseTaskFailure>(() => ResponseTaskPolicy.Fields("검토", "", null, null, null, "남은 메모", null));
        Assert.Throws<ResponseTaskFailure>(() => ResponseTaskPolicy.Fields("검토", "", "real-person", null, null, null, null));
    }
    [Fact]
    public void Completed_requires_proof_and_closed_tasks_require_reason_to_reopen()
    {
        Assert.Throws<ResponseTaskFailure>(() => ResponseTaskPolicy.Transition(ResponseTaskState.Todo, new(1, "Completed", null, null, null)));
        Assert.Throws<ResponseTaskFailure>(() => ResponseTaskPolicy.Transition(ResponseTaskState.Todo, new(1, "Completed", null, null, "javascript:alert(1)")));
        Assert.Throws<ResponseTaskFailure>(() => ResponseTaskPolicy.Transition(ResponseTaskState.Todo, new(1, "Completed", null, null, "https://user:pass@example.com")));
        Assert.Throws<ResponseTaskFailure>(() => ResponseTaskPolicy.Transition(ResponseTaskState.Completed, new(1, "Todo", null, null, null)));
        Assert.Throws<ResponseTaskFailure>(() => ResponseTaskPolicy.Transition(ResponseTaskState.Todo, new(1, "2", null, "완료", null)));
        Assert.Equal(ResponseTaskState.Completed, ResponseTaskPolicy.Transition(ResponseTaskState.Todo, new(1, "Completed", null, "확인 완료", null)));
        Assert.Equal(ResponseTaskState.Todo, ResponseTaskPolicy.Transition(ResponseTaskState.Completed, new(1, "Todo", "재확인", null, null)));
    }
}
