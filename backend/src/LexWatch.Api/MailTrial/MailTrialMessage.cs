using System.Net.Mail;
using System.Text;
using LexWatch.Api.Intake;

namespace LexWatch.Api.MailTrial;

public sealed record MailTrialMessage(string Email, string MessageId, string Marker, string Raw, string Subject, string Body)
{
    public static MailTrialMessage Create(string email, IntakeSample sample, Guid id, string marker, DateTimeOffset now)
    {
        ValidateAddress(email);
        if (id == Guid.Empty || marker.Length is < 16 or > 128 || marker.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_'))
            throw new MailTrialFailure(400, "INVALID_TRIAL_MARKER", "시험 메일 식별자가 올바르지 않습니다.");
        var messageId = $"<lexwatch-{id:N}@lexwatch-web.netlify.app>";
        var subject = $"[LexWatch 체험] {sample.Title}";
        var body = "LexWatch 실제 메일 송수신 체험입니다. 아래 고객과 사건은 가상 자료입니다.\r\n\r\n"
            + sample.Input.Subject + "\r\n" + sample.Input.Body.Replace("\r\n", "\n").Replace("\n", "\r\n")
            + "\r\n\r\n실제 메일 발신 계정의 고객 신원이나 수임 관계를 확정하는 메일이 아닙니다.\r\n";
        var mime = $"From: {email}\r\nTo: {email}\r\nDate: {now.UtcDateTime:R}\r\n"
            + $"Message-ID: {messageId}\r\nX-LexWatch-Trial: {marker}\r\n"
            + $"Subject: =?UTF-8?B?{Convert.ToBase64String(Encoding.UTF8.GetBytes(subject))}?=\r\n"
            + "MIME-Version: 1.0\r\nContent-Type: text/plain; charset=UTF-8\r\nContent-Transfer-Encoding: base64\r\n\r\n"
            + Convert.ToBase64String(Encoding.UTF8.GetBytes(body), Base64FormattingOptions.InsertLineBreaks) + "\r\n";
        return new(email, messageId, marker, Convert.ToBase64String(Encoding.UTF8.GetBytes(mime)).TrimEnd('=').Replace('+', '-').Replace('/', '_'), subject, body);
    }
    public static void ValidateAddress(string email)
    {
        if (email.Length > 254 || email.Any(char.IsControl) || !MailAddress.TryCreate(email, out var address) || address.Address != email)
            throw new MailTrialFailure(400, "INVALID_TRIAL_ADDRESS", "확인한 본인 이메일 주소가 필요합니다.");
    }
}
