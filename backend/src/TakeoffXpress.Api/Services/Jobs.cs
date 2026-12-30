using Microsoft.EntityFrameworkCore;
using TakeoffXpress.Api.Data;

namespace TakeoffXpress.Api.Services;

public record JobDetails(string? JobAddress, DateOnly? QuoteDate, DateOnly? RoughDate, DateOnly? TrimDate, string? DeviceStyle, string? BoxType, string? WiringMethod, string? FixturesBy,
    string? ServiceSize, string? ServiceType, string? MeterLocation, string? Panels, string? PanelLocations, string? UtilityDistance, string? ElectricOrGas, string? AcUnits, string? CarCharger);

/// <summary>Everything people do to a job. Each change also updates the job row, so two people changing one job at once cannot overwrite each other.</summary>
public class JobService(TakeoffDbContext db, TimeProvider clock)
{
    public const int Programs = 3;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<Job> LoadAsync(int id, CancellationToken ct) =>
        await db.Jobs.Include(j => j.SupplyHouse).Include(j => j.Checker).Include(j => j.Files).Include(j => j.Runs).ThenInclude(r => r.Lines).Include(j => j.Lines).Include(j => j.Materials)
            .Include(j => j.Events).AsSplitQuery().FirstOrDefaultAsync(j => j.Id == id, ct) ?? throw new AppException("Job not found.", 404);

    private async Task<Job> ForReviewAsync(int id, CancellationToken ct, JobStatus step = JobStatus.Review)
    {
        var job = await LoadAsync(id, ct);
        if (job.Status != step) throw new AppException("This job is not open for changes.", 409);
        return job;
    }

    private void Log(Job job, string actor, string text)
    {
        job.UpdatedAt = Now;
        job.Events.Add(new JobEvent { At = Now, Actor = actor, Text = Text.Cut(text, 1000)! });
    }

    public async Task UpdateDetailsAsync(int id, int? supplyHouseId, string projectName, string? contractorName, string? contractorEmail, JobDetails d, string actor, CancellationToken ct)
    {
        var job = await LoadAsync(id, ct);
        if (job.Status is not (JobStatus.Held or JobStatus.Queued or JobStatus.Counting or JobStatus.Review or JobStatus.ListReview)) throw new AppException("This job is not open for changes.", 409);
        if (supplyHouseId is { } h && !await db.SupplyHouses.AnyAsync(x => x.Id == h, ct)) throw new AppException("Choose a supply house.");
        contractorEmail = Text.Cut(contractorEmail, 254);
        if (contractorEmail is not null && !Text.IsEmail(contractorEmail)) throw new AppException("The contractor's email address is not valid.");
        if (contractorEmail != job.ContractorEmail) Log(job, actor, contractorEmail is null ? "Removed the contractor's email" : $"Set the contractor's email to {contractorEmail}");
        (job.SupplyHouseId, job.ProjectName, job.ContractorName, job.ContractorEmail) =
            (supplyHouseId, Text.Cut(projectName, 200) ?? throw new AppException("Enter a project name."), Text.Cut(contractorName, 150), contractorEmail);
        (job.JobAddress, job.QuoteDate, job.RoughDate, job.TrimDate) = (Text.Cut(d.JobAddress, 300), d.QuoteDate, d.RoughDate, d.TrimDate);
        (job.DeviceStyle, job.BoxType, job.WiringMethod, job.FixturesBy) = (Text.Cut(d.DeviceStyle, 150), Text.Cut(d.BoxType, 150), Text.Cut(d.WiringMethod, 150), Text.Cut(d.FixturesBy, 150));
        (job.ServiceSize, job.ServiceType, job.MeterLocation, job.Panels, job.PanelLocations) = (Text.Cut(d.ServiceSize, 150), Text.Cut(d.ServiceType, 150), Text.Cut(d.MeterLocation, 150), Text.Cut(d.Panels, 150), Text.Cut(d.PanelLocations, 150));
        (job.UtilityDistance, job.ElectricOrGas, job.AcUnits, job.CarCharger) = (Text.Cut(d.UtilityDistance, 150), Text.Cut(d.ElectricOrGas, 150), Text.Cut(d.AcUnits, 150), Text.Cut(d.CarCharger, 150));
        job.UpdatedAt = Now;
        await db.SaveChangesAsync(ct);
    }

    public async Task ReleaseAsync(int id, string actor, CancellationToken ct)
    {
        var job = await LoadAsync(id, ct);
        if (job.Status != JobStatus.Held) throw new AppException("This job is not on hold.", 409);
        if (job.SupplyHouseId is null) throw new AppException("Choose the supply house first.");
        if (job.Files.Count == 0) throw new AppException("This job has no PDF plans. Add them as a new job.");
        (job.Status, job.HoldReason) = (JobStatus.Queued, null);
        Log(job, actor, "Released for counting");
        await db.SaveChangesAsync(ct);
    }

    public async Task RejectAsync(int id, string actor, CancellationToken ct)
    {
        var job = await LoadAsync(id, ct);
        if (job.Status is not (JobStatus.Held or JobStatus.Queued or JobStatus.Review or JobStatus.ListReview)) throw new AppException("This job can no longer be closed.", 409);
        job.Status = JobStatus.Rejected;
        Log(job, actor, "Closed without sending");
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Counts again with the programs that failed. Finished counts and the checker's work are kept.</summary>
    public async Task RetryAsync(int id, string actor, CancellationToken ct)
    {
        var job = await ForReviewAsync(id, ct);
        if (job.Runs.All(r => r.Status == RunStatus.Succeeded)) throw new AppException("All the programs have already counted this job.");
        (job.Status, job.CheckersNotifiedAt) = (JobStatus.Queued, null);
        Log(job, actor, "Asked the programs that failed to count again");
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Counts from the start with all the programs. The approved numbers and the lists are thrown away.</summary>
    public async Task RecountAsync(int id, string actor, CancellationToken ct)
    {
        var job = await LoadAsync(id, ct);
        if (job.Status is not (JobStatus.Review or JobStatus.ListReview)) throw new AppException("This job is not open for changes.", 409);
        db.CountRuns.RemoveRange(job.Runs);
        job.Lines.Clear();
        job.Materials.Clear();
        (job.Status, job.CheckersNotifiedAt, job.CountApprovedAt, job.ListNotes, job.ListModel, job.ListError, job.ListFacts) = (JobStatus.Queued, null, null, null, null, null, null);
        Log(job, actor, "Asked for a new count");
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The checker's own numbers, for the whole house. An empty one is taken back.</summary>
    public async Task SetCountAsync(int id, IReadOnlyDictionary<string, int?> numbers, string actor, CancellationToken ct)
    {
        var job = await ForReviewAsync(id, ct);
        NotEarlier(job);
        var changes = new List<string>();
        foreach (var (code, number) in numbers)
        {
            if (number is { } n) CheckQuantity(n);
            var line = job.Lines.FirstOrDefault(l => l.DeviceCode == code) ?? throw new AppException("That item is not in the count. Reload the page.", 404);
            if (line.Quantity != number) changes.Add($"{Catalog.Of(code).Name} {line.Quantity?.ToString() ?? "empty"} to {number?.ToString() ?? "empty"}");
            (line.Quantity, line.Confirmed) = (number, number is not null);
        }
        if (changes.Count == 0) return;
        Log(job, actor, $"Approved numbers: {string.Join("; ", changes)}");
        await db.SaveChangesAsync(ct);
    }

    private static void NotEarlier(Job job)
    {
        if (ApprovedCount.IsEarlier(job)) throw new AppException("This job was counted room by room, the earlier way. Count it again first.", 409);
    }

    /// <summary>The checker says the count is right. Only then are the lists made.</summary>
    public async Task ApproveCountAsync(int id, TakeoffUser checker, bool acceptMissingCounts, bool acceptProblems, CancellationToken ct)
    {
        var job = await ForReviewAsync(id, ct);
        MustBeChecker(checker);
        NotEarlier(job);
        var open = Catalog.Items.Count(i => job.Lines.All(l => l.DeviceCode != i.Code || l.Quantity is null));
        if (open > 0) throw new AppException(open == 1 ? "1 approved number is still empty." : $"{open} approved numbers are still empty.");
        if (!job.Lines.Any(l => l.Quantity > 0)) throw new AppException("The count is empty.");
        var missing = job.Runs.Count(r => r.Status == RunStatus.Succeeded) < Programs;
        if (missing && !acceptMissingCounts) throw new AppException("Fewer than three programs counted this job. Try the failed ones again, or tick the box to approve anyway.");
        if (!acceptProblems && CountCheck.Problems(ApprovedCount.All(job)) is { Count: > 0 } problems) throw new AppException($"{string.Join(". ", problems)}. Correct the numbers, or tick the box to approve anyway.");
        (job.Status, job.CountApprovedAt, job.ApprovedWithMissingCounts, job.LeaseUntil, job.ListError) = (JobStatus.Listing, Now, missing, null, null);
        Log(job, checker.Email!, missing ? "Approved the count, knowing that not all programs had counted" : "Approved the count");
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Back from the lists to the count. The lists are made again after the next approval of the count.</summary>
    public async Task ReopenCountAsync(int id, string actor, CancellationToken ct)
    {
        var job = await ForReviewAsync(id, ct, JobStatus.ListReview);
        (job.Status, job.CountApprovedAt) = (JobStatus.Review, null);
        Log(job, actor, "Went back to the count");
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Makes the lists again, for example after a job detail was filled in. The checker's changes to the lists are lost.</summary>
    public async Task RebuildListsAsync(int id, string actor, CancellationToken ct)
    {
        var job = await ForReviewAsync(id, ct, JobStatus.ListReview);
        NotEarlier(job);
        (job.Status, job.LeaseUntil, job.ListError) = (JobStatus.Listing, null, null);
        Log(job, actor, "Asked for new lists");
        await db.SaveChangesAsync(ct);
    }

    public async Task SetMaterialAsync(int id, int materialLineId, decimal? quantity, string actor, CancellationToken ct)
    {
        if (quantity is { } q) CheckQuantity(q);
        var job = await ForReviewAsync(id, ct, JobStatus.ListReview);
        var line = job.Materials.FirstOrDefault(m => m.Id == materialLineId) ?? throw new AppException("That line is no longer there. Reload the page.", 404);
        if (line.Override != quantity) Log(job, actor, $"Material {line.Description}: {line.Quantity:0.##} changed to {quantity ?? line.Calculated:0.##}");
        line.Override = quantity;
        if (line.Calculated == 0 && line.Quantity == 0) job.Materials.Remove(line);
        await db.SaveChangesAsync(ct);
    }

    public async Task AddMaterialAsync(int id, MaterialList list, string description, string unit, decimal quantity, string actor, CancellationToken ct)
    {
        CheckQuantity(quantity);
        if (quantity == 0) throw new AppException("Enter a quantity.");
        var job = await ForReviewAsync(id, ct, JobStatus.ListReview);
        var text = Text.Cut(description, 200) ?? throw new AppException("Describe the material.");
        if (job.Materials.Any(m => m.Description.Equals(text, StringComparison.OrdinalIgnoreCase))) throw new AppException("That material is already on a list. Change its number instead.");
        job.Materials.Add(new MaterialLine { List = list, Sort = job.Materials.Count == 0 ? 0 : job.Materials.Max(m => m.Sort) + 1, Description = text, Unit = Text.Cut(unit, 10) ?? "ea", Override = quantity });
        Log(job, actor, $"Added {text} to the {list.ToString().ToLowerInvariant()} list: {quantity:0.##}");
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The only way anything is ever sent.</summary>
    public async Task ApproveAsync(int id, TakeoffUser checker, bool acceptDifferences, CancellationToken ct)
    {
        var job = await ForReviewAsync(id, ct, JobStatus.ListReview);
        MustBeChecker(checker);
        NotEarlier(job);
        if (job.SupplyHouse is null) throw new AppException("Choose the supply house first.");
        if (!job.Materials.Any(m => m.Quantity > 0)) throw new AppException("The material lists are empty.");
        var differs = ListCheck.Problems(job, job.Materials, ListCheck.Facts(job)).Count > 0;
        if (differs && !acceptDifferences) throw new AppException("The lists do not match the approved count. Correct them, or tick the box to approve anyway.");
        (job.Status, job.Checker, job.ApprovedAt, job.NextSendAt, job.SendError) = (JobStatus.Approved, checker, Now, Now, null);
        job.Revision++;
        Log(job, checker.Email!, differs ? "Approved the lists, knowing that they differ from the count" : "Approved the lists");
        await db.SaveChangesAsync(ct);
    }

    private static void MustBeChecker(TakeoffUser user)
    {
        if (user is not { Role: UserRole.Checker, IsActive: true }) throw new AppException("Only a checker can approve a job.", 403);
    }

    /// <summary>To correct a list after approval. It needs a new approval and goes out again marked as revised.</summary>
    public async Task ReopenAsync(int id, string actor, CancellationToken ct)
    {
        var job = await LoadAsync(id, ct);
        if (job.Status is not (JobStatus.Approved or JobStatus.Sent)) throw new AppException("Only an approved job that has not been ordered can be reopened.", 409);
        (job.Status, job.Checker, job.CheckerId, job.ApprovedAt, job.SupplierSentAt, job.ContractorSentAt, job.NextSendAt, job.SendError) = (JobStatus.ListReview, null, null, null, null, null, null, null);
        Log(job, actor, "Reopened for corrections");
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The fee is owed only now, when the contractor has placed the order. Recording it again corrects the amount until someone has been paid.</summary>
    public async Task RecordOrderAsync(int id, decimal amount, string actor, CancellationToken ct)
    {
        if (amount is <= 0 or > 100_000_000 || decimal.Round(amount, 2) != amount) throw new AppException("Enter the order amount in dollars and cents.");
        var job = await LoadAsync(id, ct);
        if (job.Status is not (JobStatus.Sent or JobStatus.Ordered)) throw new AppException("Only a job whose list was sent can be ordered.", 409);
        if (job.FeeReceivedAt is not null || job.CheckerPaidAt is not null) throw new AppException("A payment is already recorded for this order. Undo it first to change the amount.", 409);
        job.FeePercent ??= job.SupplyHouse!.FeePercent;
        job.CheckerSharePercent ??= job.SupplyHouse!.CheckerSharePercent;
        var split = FeeSplit.Of(amount, job.FeePercent.Value, job.CheckerSharePercent.Value);
        (job.Status, job.OrderAmount, job.Fee, job.CheckerFee, job.CompanyFee) = (JobStatus.Ordered, amount, split.Fee, split.Checker, split.Company);
        job.OrderedAt ??= Now;
        Log(job, actor, $"Order recorded: ${amount:N2}, fee ${split.Fee:N2}");
        await db.SaveChangesAsync(ct);
    }

    public async Task SetPaidAsync(int id, bool checker, bool done, string actor, CancellationToken ct)
    {
        var job = await LoadAsync(id, ct);
        if (job.Status != JobStatus.Ordered) throw new AppException("This job has not been ordered.", 409);
        if (checker) job.CheckerPaidAt = done ? job.CheckerPaidAt ?? Now : null;
        else job.FeeReceivedAt = done ? job.FeeReceivedAt ?? Now : null;
        Log(job, actor, (done ? "" : "Undone: ") + (checker ? $"checker paid ${job.CheckerFee:N2}" : $"fee of ${job.Fee:N2} received"));
        await db.SaveChangesAsync(ct);
    }

    private static void CheckQuantity(decimal quantity)
    {
        if (quantity is < 0 or > 1_000_000 || decimal.Round(quantity, 2) != quantity) throw new AppException("Enter a number from 0 up.");
    }
}
