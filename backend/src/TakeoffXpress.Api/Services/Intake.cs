using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TakeoffXpress.Api.Data;

namespace TakeoffXpress.Api.Services;

public record IncomingFile(string Name, byte[] Content);
public record IncomingMail(string MessageId, string From, string Subject, string Body, bool SenderVerified, List<IncomingFile> Files);

public partial class IntakeService(TakeoffDbContext db, PlanStore store, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>
    /// Makes a job from a forwarded email. Counting costs money, so it starts by itself only for plans from a supply house we know;
    /// anything else waits for a person.
    /// </summary>
    public async Task ReceiveAsync(IncomingMail mail, CancellationToken ct)
    {
        if (await db.Jobs.AnyAsync(j => j.ExternalId == mail.MessageId, ct)) return;
        var house = (await db.SupplyHouses.Where(h => h.IsActive).ToListAsync(ct)).FirstOrDefault(h => Matches(h.Senders, mail.From));
        var plans = mail.Files.Where(f => IsPdf(f.Content)).ToList();
        var others = mail.Files.Except(plans).Select(f => f.Name).ToList();
        var hold = plans.Count == 0 ? "No PDF plans were attached. If the email has a link, download the plans and add them as a new job."
            : house is null ? "The sender is not one of the supply houses' addresses."
            : !mail.SenderVerified ? "The mail service could not confirm that this email really came from the sender." : null;
        var (name, email) = ForwardedFrom(mail.Body, mail.From);
        var job = new Job
        {
            Status = hold is null ? JobStatus.Queued : JobStatus.Held, HoldReason = hold, SupplyHouse = house, ExternalId = mail.MessageId, SenderEmail = Text.Cut(mail.From, 254),
            ProjectName = Text.Cut(ForwardPrefix().Replace(mail.Subject, ""), 200) ?? "Untitled plans", ContractorName = Text.Cut(name, 150), ContractorEmail = email,
            Message = Text.Cut(mail.Body, 4000)
        };
        await SaveAsync(job, plans, "email", $"Plans received from {mail.From}" + (others.Count > 0 ? $". Not PDF, so not kept: {string.Join(", ", others)}" : ""), ct);
    }

    public async Task<Job> CreateAsync(int supplyHouseId, string projectName, string? contractorName, string? contractorEmail, List<IncomingFile> files, string actor, CancellationToken ct)
    {
        if (files.Count == 0) throw new AppException("Add at least one PDF.");
        if (files.FirstOrDefault(f => !IsPdf(f.Content)) is { } bad) throw new AppException($"{bad.Name} is not a PDF.");
        if (!await db.SupplyHouses.AnyAsync(h => h.Id == supplyHouseId && h.IsActive, ct)) throw new AppException("Choose a supply house.");
        if (Text.Cut(contractorEmail, 254) is { } e && !Text.IsEmail(e)) throw new AppException("The contractor's email address is not valid.");
        var job = new Job
        {
            Status = JobStatus.Queued, SupplyHouseId = supplyHouseId, ProjectName = Text.Cut(projectName, 200) ?? throw new AppException("Enter a project name."),
            ContractorName = Text.Cut(contractorName, 150), ContractorEmail = Text.Cut(contractorEmail, 254)
        };
        await SaveAsync(job, files, actor, "Plans uploaded", ct);
        return job;
    }

    private async Task SaveAsync(Job job, List<IncomingFile> plans, string actor, string text, CancellationToken ct)
    {
        job.ReceivedAt = job.UpdatedAt = Now;
        job.Events.Add(new JobEvent { At = Now, Actor = actor, Text = Text.Cut(text, 1000)! });
        try
        {
            foreach (var f in plans)
                job.Files.Add(new PlanFile { Name = Text.Cut(Path.GetFileName(f.Name.Replace('\\', '/')), 255) ?? "plans.pdf", Size = f.Content.Length, StoredName = await store.SaveAsync(f.Content, ct) });
            db.Jobs.Add(job);
            await db.SaveChangesAsync(ct);
        }
        catch (Exception e)
        {
            foreach (var f in job.Files) store.Delete(f.StoredName);
            // The same email delivered twice at the same moment: the other delivery made the job.
            if (e is DbUpdateException && job.ExternalId is { } id && await db.Jobs.AsNoTracking().AnyAsync(j => j.ExternalId == id, CancellationToken.None)) return;
            throw;
        }
    }

    public static bool Matches(string senders, string from) => senders.Split([',', ';', '\n', ' '], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Any(s => s.StartsWith('@') ? from.EndsWith(s, StringComparison.OrdinalIgnoreCase) : from.Equals(s, StringComparison.OrdinalIgnoreCase));

    public static bool IsPdf(byte[] content) => content.AsSpan(0, Math.Min(content.Length, 1024)).IndexOf("%PDF-"u8) >= 0;

    [GeneratedRegex(@"^\s*((fwd?|re|aw)\s*:\s*)+", RegexOptions.IgnoreCase)] private static partial Regex ForwardPrefix();
    [GeneratedRegex(@"^[>\s*]*From:[\s*]*(?<name>[^<\[\r\n]*?)[\s""*]*[<\[](?:mailto:)?(?<email>[^\s>\]]+@[^\s>\]]+)[>\]]", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex FromLine();

    /// <summary>Who wrote to the supply house, from the "From:" line that mail programs put in a forward. A guess the checker sees before approving.</summary>
    public static (string? Name, string? Email) ForwardedFrom(string body, string forwarder)
    {
        var m = FromLine().Match(body);
        if (!m.Success || !Text.IsEmail(m.Groups["email"].Value) || m.Groups["email"].Value.Equals(forwarder, StringComparison.OrdinalIgnoreCase)) return (null, null);
        return (Text.Cut(m.Groups["name"].Value.Trim(' ', '"', '\''), 150), m.Groups["email"].Value);
    }
}
