using System.Security.Cryptography;
using System.Text;

namespace LexWatch.Api.MailTrial;

public sealed record MailTrialOptions
{
    public bool Enabled { get; init; }
    public string Origin { get; init; } = "https://lexwatch-web.netlify.app";
    public string GatewayKey { get; init; } = "";
    public string AccountKey { get; init; } = "";
    public string GoogleClientId { get; init; } = "";
    public string GoogleClientSecret { get; init; } = "";
    public string[] AllowedEmails { get; init; } = [];
    public const int SessionMinutes = 20;
    public const int DailyAttempts = 10;
    public const int MaxSessions = 100;
    public const int MaxRuns = 20;
    public string CallbackUri => Origin.TrimEnd('/') + "/api/mail-trial/oauth/callback";
    public static readonly string[] Scopes = ["openid", "email", "https://www.googleapis.com/auth/gmail.send", "https://www.googleapis.com/auth/gmail.readonly"];
    public bool IsLoopback => Uri.TryCreate(Origin, UriKind.Absolute, out var uri) && uri.IsLoopback;
    public bool Ready => Enabled && ValidOrigin(Origin) && IsKey(GatewayKey) && IsKey(AccountKey)
        && GoogleClientId.EndsWith(".apps.googleusercontent.com", StringComparison.Ordinal)
        && !string.IsNullOrWhiteSpace(GoogleClientSecret) && AllowedEmails.Length > 0;

    public static MailTrialOptions From(IConfiguration cfg) => new()
    {
        Enabled = bool.TryParse(cfg["MAIL_TRIAL_ENABLED"], out var enabled) && enabled,
        Origin = (cfg["MAIL_TRIAL_ORIGIN"] ?? "https://lexwatch-web.netlify.app").TrimEnd('/'),
        GatewayKey = cfg["MAIL_TRIAL_GATEWAY_KEY"] ?? "",
        AccountKey = cfg["MAIL_TRIAL_ACCOUNT_KEY"] ?? "",
        GoogleClientId = cfg["MAIL_TRIAL_GOOGLE_CLIENT_ID"] ?? "",
        GoogleClientSecret = cfg["MAIL_TRIAL_GOOGLE_CLIENT_SECRET"] ?? "",
        AllowedEmails = (cfg["MAIL_TRIAL_ALLOWED_EMAILS"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
    };
    public string Hash(string purpose, string value)
    {
        if (!IsKey(AccountKey)) throw new MailTrialFailure(503, "MAIL_TRIAL_NOT_CONFIGURED", "실제 메일 체험 설정이 준비되지 않았습니다.");
        return Convert.ToHexStringLower(HMACSHA256.HashData(Convert.FromBase64String(AccountKey), Encoding.UTF8.GetBytes(purpose + "\0" + value)));
    }
    public bool AllowsEmail(string email) => AllowedEmails.Contains(email, StringComparer.OrdinalIgnoreCase);
    private static bool IsKey(string value)
    {
        Span<byte> bytes = stackalloc byte[64];
        return Convert.TryFromBase64String(value, bytes, out var length) && length >= 32;
    }
    private static bool ValidOrigin(string value) => Uri.TryCreate(value, UriKind.Absolute, out var u)
        && (u.Scheme == "https" || u.Scheme == "http" && u.IsLoopback)
        && u.AbsolutePath == "/" && string.IsNullOrEmpty(u.Query) && string.IsNullOrEmpty(u.Fragment) && string.IsNullOrEmpty(u.UserInfo);
}
