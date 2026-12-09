using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.DataProtection;

namespace LexWatch.Api.MailTrial;

public sealed record MailTrialConnection(string Cookie, MailTrialSession Session);

public sealed partial class MailTrialSession
{
    private readonly IDataProtector _protector;
    private readonly TimeProvider _time;
    private readonly CancellationTokenSource _lifetime = new();
    private string? _protectedToken;
    private int _active = 1;
    [JsonIgnore] public object Sync { get; } = new();
    [JsonIgnore] public SemaphoreSlim Gate { get; } = new(1, 1);
    [JsonIgnore] public CancellationToken Lifetime { get; }
    public Guid Id { get; } = Guid.NewGuid();
    public string AccountHash { get; }
    public string Email { get; private set; }
    public string Csrf { get; } = RandomValue();
    public DateTimeOffset ExpiresAt { get; }
    public bool Active => Volatile.Read(ref _active) == 1 && _time.GetUtcNow() < ExpiresAt;

    internal MailTrialSession(string accountHash, string email, string token, DateTimeOffset expiresAt, IDataProtector protector, TimeProvider time)
    {
        AccountHash = accountHash; Email = email; ExpiresAt = expiresAt; _protector = protector; _time = time;
        _protectedToken = protector.Protect(token); Lifetime = _lifetime.Token;
    }
    public string Token()
    {
        lock (Sync)
        {
            RequireActive();
            return _protector.Unprotect(_protectedToken!);
        }
    }
    public void RequireActive()
    {
        if (!Active) throw new MailTrialFailure(401, "MAIL_TRIAL_EXPIRED", "연결 시간이 끝났습니다. Google로 다시 연결해 주세요.");
    }
    public bool CheckCsrf(string? value) => Active && value is { Length: > 0 and <= 128 }
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Csrf), Encoding.UTF8.GetBytes(value));
    internal void Close()
    {
        lock (Sync)
        {
            if (Interlocked.Exchange(ref _active, 0) == 0) return;
            _protectedToken = null; Email = ""; ClearRuns();
        }
        _lifetime.Cancel();
    }
    partial void ClearRuns();
    internal static string RandomValue() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

/// <summary>Process-local only. A process restart intentionally invalidates every connection.</summary>
public sealed class MailTrialSessionStore(TimeProvider time, MailTrialOptions options, IDataProtectionProvider protection)
{
    private readonly object _sync = new();
    private readonly Dictionary<string, MailTrialSession> _sessions = [];
    private readonly IDataProtector _protector = protection.CreateProtector("LexWatch.MailTrial.AccessToken.v1");

    public MailTrialConnection Create(string subject, string email, string token, DateTimeOffset tokenExpiresAt)
    {
        if (string.IsNullOrWhiteSpace(subject) || subject.Length > 256 || string.IsNullOrWhiteSpace(token) || token.Length > 8192)
            throw new MailTrialFailure(401, "GOOGLE_IDENTITY_INVALID", "Google 연결 정보를 확인하지 못했습니다.");
        MailTrialMessage.ValidateAddress(email);
        var now = time.GetUtcNow();
        var expiry = tokenExpiresAt < now.AddMinutes(MailTrialOptions.SessionMinutes) ? tokenExpiresAt : now.AddMinutes(MailTrialOptions.SessionMinutes);
        if (expiry <= now) throw new MailTrialFailure(401, "MAIL_TRIAL_EXPIRED", "연결 유효 시간이 끝났습니다.");
        Sweep();
        lock (_sync)
        {
            if (_sessions.Count >= MailTrialOptions.MaxSessions)
                throw new MailTrialFailure(429, "MAIL_TRIAL_CAPACITY", "체험 연결이 많습니다. 잠시 후 다시 시도해 주세요.");
            var cookie = MailTrialSession.RandomValue();
            var session = new MailTrialSession(options.Hash("account", subject), email, token, expiry, _protector, time);
            _sessions.Add(CookieHash(cookie), session);
            return new(cookie, session);
        }
    }
    public MailTrialSession? Resolve(string? cookie)
    {
        if (cookie is null || cookie.Length != 43) return null;
        MailTrialSession? session;
        lock (_sync) _sessions.TryGetValue(CookieHash(cookie), out session);
        if (session is null) return null;
        if (session.Active) return session;
        Remove(cookie); return null;
    }
    public void Remove(string? cookie)
    {
        if (cookie is null || cookie.Length != 43) return;
        MailTrialSession? session;
        lock (_sync) _sessions.Remove(CookieHash(cookie), out session);
        session?.Close();
    }
    public void Sweep()
    {
        List<MailTrialSession> removed = [];
        lock (_sync)
            foreach (var key in _sessions.Where(x => !x.Value.Active).Select(x => x.Key).ToArray())
            { removed.Add(_sessions[key]); _sessions.Remove(key); }
        foreach (var session in removed) session.Close();
    }
    private static string CookieHash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
