using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mail;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LexWatch.Api.MailTrial;

public interface IGmailTrialGateway
{
    Task<string> SendAsync(string token, MailTrialMessage message, CancellationToken ct);
    Task<string?> FindInboxAsync(string token, MailTrialMessage message, string? sentId, CancellationToken ct);
}

public sealed partial class GmailTrialGateway(HttpClient http) : IGmailTrialGateway
{
    private const string Root = "https://gmail.googleapis.com/gmail/v1/users/me/messages";
    public async Task<string> SendAsync(string token, MailTrialMessage message, CancellationToken ct)
    {
        using var request = Request(HttpMethod.Post, Root + "/send", token);
        request.Content = JsonContent.Create(new { raw = message.Raw });
        using var data = await Fetch(request, true, ct);
        return ReadId(data.RootElement) ?? throw new MailTrialFailure(502, "GMAIL_SEND_UNKNOWN", "메일 발송 결과를 확인하지 못했습니다. 자동으로 다시 보내지 않습니다.", true);
    }
    public async Task<string?> FindInboxAsync(string token, MailTrialMessage message, string? sentId, CancellationToken ct)
    {
        if (sentId is not null && await IsInbox(token, sentId, message, ct)) return sentId;
        var query = Uri.EscapeDataString("rfc822msgid:" + message.MessageId.Trim('<', '>'));
        using var request = Request(HttpMethod.Get, $"{Root}?q={query}&labelIds=INBOX&maxResults=10", token);
        using var data = await Fetch(request, false, ct);
        if (data.RootElement.ValueKind != JsonValueKind.Object || !data.RootElement.TryGetProperty("messages", out var messages)
            || messages.ValueKind != JsonValueKind.Array) return null;
        foreach (var found in messages.EnumerateArray().Take(10))
            if (ReadId(found) is { } id && id != sentId && await IsInbox(token, id, message, ct)) return id;
        return null;
    }
    private async Task<bool> IsInbox(string token, string id, MailTrialMessage message, CancellationToken ct)
    {
        if (!IdPattern().IsMatch(id)) return false;
        using var request = Request(HttpMethod.Get, $"{Root}/{id}?format=metadata&metadataHeaders=Message-ID&metadataHeaders=From&metadataHeaders=To&metadataHeaders=X-LexWatch-Trial", token);
        using var data = await Fetch(request, false, ct, allowNotFound: true);
        var root = data.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("labelIds", out var labels) || labels.ValueKind != JsonValueKind.Array
            || !labels.EnumerateArray().Any(x => x.ValueKind == JsonValueKind.String && x.GetString() == "INBOX")
            || !root.TryGetProperty("payload", out var payload) || payload.ValueKind != JsonValueKind.Object
            || !payload.TryGetProperty("headers", out var headers) || headers.ValueKind != JsonValueKind.Array) return false;
        string? Header(string name) => headers.EnumerateArray().FirstOrDefault(h => h.ValueKind == JsonValueKind.Object
            && h.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String && string.Equals(n.GetString(), name, StringComparison.OrdinalIgnoreCase))
            is var value && value.ValueKind == JsonValueKind.Object && value.TryGetProperty("value", out var text) && text.ValueKind == JsonValueKind.String ? text.GetString() : null;
        static bool Address(string? raw, string expected) => raw is not null && !raw.Any(char.IsControl)
            && MailAddress.TryCreate(raw, out var address) && string.Equals(address.Address, expected, StringComparison.OrdinalIgnoreCase);
        return Header("Message-ID") == message.MessageId && Header("X-LexWatch-Trial") == message.Marker
            && Address(Header("From"), message.Email) && Address(Header("To"), message.Email);
    }
    private static HttpRequestMessage Request(HttpMethod method, string url, string token)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }
    private async Task<JsonDocument> Fetch(HttpRequestMessage request, bool sending, CancellationToken ct, bool allowNotFound = false)
    {
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (allowNotFound && response.StatusCode == HttpStatusCode.NotFound) return JsonDocument.Parse("{}");
            if (!response.IsSuccessStatusCode) throw ProviderFailure((int)response.StatusCode, sending);
            // Gmail metadata is bounded; never load an unbounded provider body or an attachment.
            await response.Content.LoadIntoBufferAsync(128 * 1024, ct);
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        }
        catch (MailTrialFailure) { throw; }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException)
        {
            throw new MailTrialFailure(502, sending ? "GMAIL_SEND_UNKNOWN" : "GMAIL_RECEIPT_UNAVAILABLE",
                sending ? "메일 발송 결과를 확인하지 못했습니다. 자동으로 다시 보내지 않습니다." : "수신 확인을 완료하지 못했습니다. 잠시 후 다시 확인해 주세요.", sending);
        }
    }
    private static MailTrialFailure ProviderFailure(int status, bool sending) => status switch
    {
        401 => new(401, "GMAIL_RECONNECT_REQUIRED", "Google 연결이 만료됐습니다. 다시 연결해 주세요."),
        403 => new(403, "GMAIL_ACCESS_DENIED", "Gmail 권한을 확인할 수 없습니다. 필요한 권한으로 다시 연결해 주세요."),
        429 => new(429, "GMAIL_RATE_LIMIT", "Gmail 요청 한도에 도달했습니다. 잠시 후 다시 확인해 주세요."),
        >=400 and <500 when sending => new(502, "GMAIL_SEND_REJECTED", "Gmail이 시험 메일 발송 요청을 거절했습니다."),
        _ => new(502, sending ? "GMAIL_SEND_UNKNOWN" : "GMAIL_RECEIPT_UNAVAILABLE", "Gmail 처리 결과를 확인하지 못했습니다.", sending),
    };
    private static string? ReadId(JsonElement data) => data.ValueKind == JsonValueKind.Object && data.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String
        && id.GetString() is { } value && IdPattern().IsMatch(value) ? value : null;
    [GeneratedRegex("^[a-zA-Z0-9_-]{1,128}$")]
    private static partial Regex IdPattern();
}
