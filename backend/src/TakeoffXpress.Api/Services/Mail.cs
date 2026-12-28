using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace TakeoffXpress.Api.Services;

public record MailAttachment(string Name, string ContentType, byte[] Content);
public record Mail(string To, string Subject, string Text, string Html, params MailAttachment[] Attachments);

public interface ITakeoffMailSender
{
    Task SendAsync(Mail mail, CancellationToken ct);
}

/// <summary>Any SMTP provider: Email__Host, Email__Port, Email__Username, Email__Password, Email__From.</summary>
public class SmtpMailSender(TakeoffConfig config) : ITakeoffMailSender
{
    public async Task SendAsync(Mail mail, CancellationToken ct)
    {
        using var smtp = new SmtpClient { Timeout = 30_000 };
        var port = config.GetValue("Email:Port", 587);
        await smtp.ConnectAsync(config["Email:Host"]!.Trim(), port, port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, ct);
        if (!string.IsNullOrWhiteSpace(config["Email:Username"])) await smtp.AuthenticateAsync(config["Email:Username"]!.Trim(), config["Email:Password"] ?? "", ct);
        await smtp.SendAsync(new SendRequest(ToMessage(mail, config["Email:From"] ?? throw new InvalidOperationException("TakeoffXpress__Email__From is not set."))), ct);
        await smtp.DisconnectAsync(true, ct);
    }

    public static MimeMessage ToMessage(Mail mail, string from)
    {
        var m = new MimeMessage { Subject = mail.Subject };
        m.From.Add(new MailboxAddress("TakeoffXpress", from.Trim()));
        m.To.Add(new MailboxAddress("", mail.To));
        var body = new BodyBuilder { TextBody = mail.Text, HtmlBody = mail.Html };
        foreach (var a in mail.Attachments) body.Attachments.Add(a.Name, a.Content, ContentType.Parse(a.ContentType));
        m.Body = body.ToMessageBody();
        return m;
    }
}

/// <summary>Test mode: saves each message as an .eml file instead of sending it.</summary>
public class FolderMailSender(string folder) : ITakeoffMailSender
{
    public async Task SendAsync(Mail mail, CancellationToken ct)
    {
        Directory.CreateDirectory(folder);
        await SmtpMailSender.ToMessage(mail, "lists@takeoffxpress.example").WriteToAsync(Path.Combine(folder, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.eml"), ct);
    }
}

public class NoMailServer : ITakeoffMailSender
{
    public Task SendAsync(Mail mail, CancellationToken ct) => throw new InvalidOperationException("No mail server is set up (TakeoffXpress__Email__Host).");
}
