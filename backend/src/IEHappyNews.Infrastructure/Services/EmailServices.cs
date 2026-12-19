using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Channels;
using IEHappyNews.Core;
using IEHappyNews.Core.Dtos;
using IEHappyNews.Core.Entities;
using IEHappyNews.Infrastructure.Data;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace IEHappyNews.Infrastructure.Services;

public interface IEmailSender
{
    /// <summary>False until the Email settings are filled in. Email features stay switched off meanwhile.</summary>
    bool IsConfigured { get; }
    Task SendAsync(string toAddress, string fromName, string subject, string body, CancellationToken ct);
}

/// <summary>
/// Sends plain-text email through any SMTP provider. Settings come from configuration
/// (environment variables Email__Host, Email__Port, Email__Username, Email__Password, Email__From).
/// </summary>
public class SmtpEmailSender(IConfiguration config) : IEmailSender
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(config["Email:Host"]) && !string.IsNullOrWhiteSpace(config["Email:From"]);

    public async Task SendAsync(string toAddress, string fromName, string subject, string body, CancellationToken ct)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(fromName, config["Email:From"]!.Trim()));
        message.To.Add(new MailboxAddress("", toAddress));
        message.Subject = subject;
        message.Body = new TextPart("plain") { Text = body };

        using var smtp = new SmtpClient { Timeout = 20_000, CheckCertificateRevocation = config.GetValue("Email:CheckRevocation", true) };
        var port = config.GetValue("Email:Port", 587);
        // Encryption is required unless it is switched off on purpose for a local test mail server.
        var security = !config.GetValue("Email:RequireTls", true) ? SecureSocketOptions.None
            : port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await smtp.ConnectAsync(config["Email:Host"]!.Trim(), port, security, ct);
        if (!string.IsNullOrWhiteSpace(config["Email:Username"]))
            await smtp.AuthenticateAsync(config["Email:Username"]!.Trim(), config["Email:Password"] ?? "", ct);
        await smtp.SendAsync(new SendRequest(message), ct);
        await smtp.DisconnectAsync(true, ct);
    }
}

/// <summary>
/// Work done after the visitor has had their answer, so a slow or broken mail server never delays or fails a request,
/// and response times never reveal whether an account exists.
/// </summary>
public class BackgroundEmailQueue(ILogger<BackgroundEmailQueue> logger)
{
    public sealed record Job(int SiteId, string Name, Func<IServiceProvider, CancellationToken, Task> Run);

    private readonly Channel<Job> channel = Channel.CreateBounded<Job>(500);

    public ChannelReader<Job> Reader => channel.Reader;

    public void Enqueue(Job job)
    {
        if (!channel.Writer.TryWrite(job)) logger.LogWarning("Email queue is full; dropped {Job} for site {SiteId}", job.Name, job.SiteId);
    }
}

public class EmailBackgroundService(BackgroundEmailQueue queue, IServiceScopeFactory scopes, ILogger<EmailBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var job in queue.Reader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    scope.ServiceProvider.GetRequiredService<TenantContext>().SetSite(job.SiteId, "background");
                    await job.Run(scope.ServiceProvider, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Email job {Job} failed for site {SiteId}", job.Name, job.SiteId);
                }
            }
        }
        catch (OperationCanceledException) { /* shutting down */ }
    }
}

/// <summary>Tells the editors that a reader has sent in a story.</summary>
public class SubmissionAlertService(AppDbContext db, IEmailSender email, BackgroundEmailQueue queue, ITenantContext tenant, ILogger<SubmissionAlertService> logger)
{
    public void QueueAlert(int submissionId)
    {
        if (!email.IsConfigured) return;
        queue.Enqueue(new(tenant.RequireSiteId(), "submission-alert",
            (sp, ct) => sp.GetRequiredService<SubmissionAlertService>().SendAsync(submissionId, ct)));
    }

    public async Task SendAsync(int submissionId, CancellationToken ct)
    {
        var s = await db.StorySubmissions.AsNoTracking().FirstOrDefaultAsync(x => x.SubmissionId == submissionId, ct);
        if (s is null) return;
        var siteName = await db.SiteSettings.AsNoTracking().Select(x => x.WebsiteName).FirstAsync(ct);
        var pending = await db.StorySubmissions.CountAsync(x => x.Status == SubmissionStatus.Pending, ct);
        var recipients = await db.UserSites.AsNoTracking().Where(u => u.User!.IsActive && u.User.Email != null).Select(u => u.User!.Email!).ToListAsync(ct);

        var purpose = MediaFile.SubmissionPurpose(submissionId);
        var files = await db.MediaFiles.AsNoTracking().Where(m => m.Purpose == purpose && !m.IsDeleted).OrderBy(m => m.MediaFileId).Select(m => m.OriginalFileName).ToListAsync(ct);

        var body = $"""
            A reader has sent in a happy news story.

            Article:   {(s.OriginalUrl.Length > 0 ? s.OriginalUrl : "(no link: the reader sent their own work)")}
            Attached:  {(files.Count > 0 ? string.Join(", ", files) : "(nothing)")}
            Headline:  {s.SuggestedHeadline ?? "(none suggested)"}
            Sent by:   {s.ContributorName ?? "(no name given)"}
            Comments:  {s.Comments ?? "(none)"}

            Waiting for review: {pending}

            Nothing is published until you approve it. Sign in to the Wire Room and open Submissions.
            Links and files come from a reader, so check them before you open them.
            """;
        foreach (var to in recipients)
        {
            try { await email.SendAsync(to, siteName, $"{siteName}: new story submitted", body, ct); }
            catch (Exception ex) when (!ct.IsCancellationRequested) { logger.LogError(ex, "Could not send the alert for submission {SubmissionId}", submissionId); }
        }
    }
}

/// <summary>
/// "Forgot password": emails a one-time code that is typed into the page the person already has open.
/// A code is used instead of a link so that no email ever depends on which web address the request came from.
/// </summary>
public class PasswordResetService(AppDbContext db, UserManager<ApplicationUser> users, IEmailSender email, BackgroundEmailQueue queue,
    ITenantContext tenant, AuditService audit)
{
    public const string InvalidCode = "That code is not correct or has expired. Check it, or ask for a new one.";
    public const string NotAvailable = "Password reset by email is not set up on this website. Ask an administrator to set a new password for you.";
    private const string Provider = "IEHN.PasswordReset";
    private const string TokenName = "code";
    private const int MaxAttempts = 5;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(1);
    // No 0/O, 1/I/L: the code is often read from a phone and typed on a computer.
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    private sealed record StoredCode(string Hash, DateTime Issued, int Attempts);

    public bool IsAvailable => email.IsConfigured;

    public void Request(string? address)
    {
        if (!IsAvailable) throw new AppValidationException("email", NotAvailable);
        var clean = address?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(clean) || clean.Length > 256) return;
        queue.Enqueue(new(tenant.RequireSiteId(), "password-reset", (sp, ct) => sp.GetRequiredService<PasswordResetService>().SendCodeAsync(clean, ct)));
    }

    /// <summary>The account, only if it is active and belongs to the current website.</summary>
    private async Task<ApplicationUser?> FindAsync(string address)
    {
        var user = await users.FindByEmailAsync(address);
        return user is { IsActive: true } && await db.UserSites.AnyAsync(u => u.UserId == user.Id) ? user : null;
    }

    private async Task<StoredCode?> ReadAsync(ApplicationUser user)
    {
        var json = await users.GetAuthenticationTokenAsync(user, Provider, TokenName);
        return json is null ? null : JsonSerializer.Deserialize<StoredCode>(json);
    }

    private Task StoreAsync(ApplicationUser user, StoredCode code) =>
        users.SetAuthenticationTokenAsync(user, Provider, TokenName, JsonSerializer.Serialize(code));

    public async Task SendCodeAsync(string address, CancellationToken ct)
    {
        var user = await FindAsync(address);
        if (user is null) return;
        var existing = await ReadAsync(user);
        if (existing != null && DateTime.UtcNow - existing.Issued < Cooldown) return;

        var code = RandomNumberGenerator.GetString(Alphabet, 8);
        await StoreAsync(user, new StoredCode(users.PasswordHasher.HashPassword(user, code), DateTime.UtcNow, 0));
        var siteName = await db.SiteSettings.AsNoTracking().Select(x => x.WebsiteName).FirstAsync(ct);
        audit.Log("PasswordResetRequested", "User", user.Id, user.Email);
        await db.SaveChangesAsync(ct);
        await email.SendAsync(user.Email!, siteName, $"{siteName}: your password reset code", $"""
            Your code to choose a new Wire Room password is:

                {code[..4]}-{code[4..]}

            Type it on the page where you asked for it. It works once and expires in 15 minutes.

            If you did not ask for this, ignore this email. Your password has not changed.
            Never give this code to anyone.
            """, ct);
    }

    public async Task ResetAsync(ResetPasswordWithCodeRequest r)
    {
        if (!IsAvailable) throw new AppValidationException("email", NotAvailable);
        var code = new string((r.Code ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
        var user = await FindAsync(r.Email?.Trim().ToLowerInvariant() ?? "");
        var stored = user is null ? null : await ReadAsync(user);
        if (user is null || stored is null || DateTime.UtcNow - stored.Issued > Lifetime || stored.Attempts >= MaxAttempts)
            throw new AppValidationException("code", InvalidCode);

        if (users.PasswordHasher.VerifyHashedPassword(user, stored.Hash, code) == PasswordVerificationResult.Failed)
        {
            await StoreAsync(user, stored with { Attempts = stored.Attempts + 1 });
            throw new AppValidationException("code", InvalidCode);
        }

        var token = await users.GeneratePasswordResetTokenAsync(user);
        var result = await users.ResetPasswordAsync(user, token, r.NewPassword ?? "");
        if (!result.Succeeded) throw new AppValidationException("newPassword", string.Join(" ", result.Errors.Select(e => e.Description)));
        await users.RemoveAuthenticationTokenAsync(user, Provider, TokenName);
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        audit.Log("PasswordResetCompleted", "User", user.Id, user.Email);
        await db.SaveChangesAsync();
    }
}
