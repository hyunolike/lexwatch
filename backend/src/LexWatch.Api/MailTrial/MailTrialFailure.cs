namespace LexWatch.Api.MailTrial;

/// <summary>Only safe public messages; never retain a provider response or credential.</summary>
public sealed class MailTrialFailure(int status, string code, string message, bool uncertain = false) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
    public bool Uncertain { get; } = uncertain;
}
