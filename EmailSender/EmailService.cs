using System.Text;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace EmailSender;

/// <summary>Thông tin một email cần gửi.</summary>
public sealed record EmailDraft(
    string FromAddress,
    string FromName,
    IReadOnlyList<string> To,
    IReadOnlyList<string> Cc,
    string Subject,
    string Body,
    IReadOnlyList<string> Attachments);

/// <summary>
/// Gửi email qua Gmail SMTP (smtp.gmail.com:587, STARTTLS) bằng App Password.
/// Nội dung và tiêu đề được mã hóa UTF-8 nên hiển thị đúng tiếng Việt.
/// </summary>
public static class EmailService
{
    public const string SmtpHost = "smtp.gmail.com";
    public const int SmtpPort = 587;

    // Gmail giới hạn tổng dung lượng email khoảng 25 MB.
    public const long MaxAttachmentBytes = 25L * 1024 * 1024;

    private static readonly char[] AddressSeparators = [';', ',', '\r', '\n'];

    /// <summary>
    /// Tách chuỗi nhiều địa chỉ (ngăn bởi ; , hoặc xuống dòng).
    /// Trả về danh sách địa chỉ hợp lệ và danh sách phần không hợp lệ.
    /// </summary>
    public static (List<string> Valid, List<string> Invalid) ParseAddresses(string? text)
    {
        var valid = new List<string>();
        var invalid = new List<string>();

        foreach (string raw in (text ?? "").Split(AddressSeparators, StringSplitOptions.RemoveEmptyEntries))
        {
            string part = raw.Trim();
            if (part.Length == 0)
                continue;

            if (IsValidAddress(part))
                valid.Add(part);
            else
                invalid.Add(part);
        }

        return (valid, invalid);
    }

    public static bool IsValidAddress(string address) =>
        MailboxAddress.TryParse(address, out var mailbox) &&
        mailbox.Address.Contains('@') &&
        mailbox.Address.IndexOf('.', mailbox.Address.IndexOf('@')) > 0;

    /// <summary>App Password Google hiển thị dạng "abcd efgh ijkl mnop": bỏ khoảng trắng.</summary>
    public static string NormalizeAppPassword(string password) =>
        new(password.Where(c => !char.IsWhiteSpace(c)).ToArray());

    public static MimeMessage BuildMessage(EmailDraft draft)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(draft.FromName.Trim(), draft.FromAddress.Trim()));

        foreach (string to in draft.To)
            message.To.Add(MailboxAddress.Parse(to));
        foreach (string cc in draft.Cc)
            message.Cc.Add(MailboxAddress.Parse(cc));

        message.Subject = draft.Subject;

        var builder = new BodyBuilder { TextBody = draft.Body };
        foreach (string path in draft.Attachments)
            builder.Attachments.Add(path);

        message.Body = builder.ToMessageBody();
        return message;
    }

    /// <summary>
    /// Kết nối Gmail, STARTTLS, đăng nhập và gửi. Nhật ký giao thức SMTP
    /// (EHLO, STARTTLS, AUTH, MAIL FROM, RCPT TO, DATA...) được trả qua <paramref name="protocolLog"/>,
    /// phần mật khẩu bị che.
    /// </summary>
    public static async Task<SendResult> SendAsync(
        EmailDraft draft,
        string appPassword,
        Action<string>? protocolLog = null,
        CancellationToken ct = default)
    {
        var message = BuildMessage(draft);

        using var logStream = new MemoryStream();
        using (var client = new SmtpClient(new ProtocolLogger(logStream, leaveOpen: true) { RedactSecrets = true }))
        {
            try
            {
                await client.ConnectAsync(SmtpHost, SmtpPort, SecureSocketOptions.StartTls, ct);
                await client.AuthenticateAsync(draft.FromAddress.Trim(), NormalizeAppPassword(appPassword), ct);
                var result = await client.SendAsync(message, ct);
                await client.DisconnectAsync(true, ct);
                return result;
            }
            finally
            {
                protocolLog?.Invoke(Encoding.UTF8.GetString(logStream.ToArray()));
            }
        }
    }
}
