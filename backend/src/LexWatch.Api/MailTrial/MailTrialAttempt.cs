namespace LexWatch.Api.MailTrial;

// Only irreversible HMAC keys and an attempt timestamp survive a session.
public sealed class MailTrialAttempt
{
    public string AccountHash { get; set; } = "";
    public string RequestHash { get; set; } = "";
    public DateTimeOffset At { get; set; }
}
