using Microsoft.EntityFrameworkCore;
using TakeoffXpress.Api.Data;

namespace TakeoffXpress.Api.Services;

public record JobDetails(string? JobAddress, DateOnly? QuoteDate, DateOnly? RoughDate, DateOnly? TrimDate, string? DeviceStyle, string? BoxType, string? WiringMethod, string? RecessedType, int? SquareFootage, string? FixturesBy);

/// <summary>Everything people do to a job. Each change also updates the job row, so two people changing one job at once cannot overwrite each other.</summary>
public class JobService(TakeoffDbContext db, TimeProvider clock)
{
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
        if (d.SquareFootage is < 1 or > 10_000_000) throw new AppException("Enter the square footage as a whole number, or leave it empty.");
        (job.JobAddress, job.QuoteDate, job.RoughDate, job.TrimDate, job.SquareFootage) = (Text.Cut(d.JobAddress, 300), d.QuoteDate, d.RoughDate, d.TrimDate, d.SquareFootage);
        (job.DeviceStyle, job.BoxType, job.WiringMethod, job.RecessedType, job.FixturesBy) =
            (Text.Cut(d.DeviceStyle, 150), Text.Cut(d.BoxType, 150), Text.Cut(d.WiringMethod, 150), Text.Cut(d.RecessedType, 150), Text.Cut(d.FixturesBy, 150));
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

    public async Task SetLineAsync(int id, int lineId, int quantity, string actor, CancellationToken ct)
    {
        CheckQuantity(quantity);
        var job = await ForReviewAsync(id, ct);
        var line = job.Lines.FirstOrDefault(l => l.Id == lineId) ?? throw new AppException("That line is no longer there. Reload the page.", 404);
        if (line.Quantity != quantity) Log(job, actor, $"{line.Room}, {await LabelAsync(line, ct)}: {line.Quantity?.ToString() ?? "no number"} changed to {quantity}");
        (line.Quantity, line.Confirmed, job.UpdatedAt) = (quantity, true, Now);
        await db.SaveChangesAsync(ct);
    }

    public async Task AddLineAsync(int id, string room, int gang, IReadOnlyList<(string Code, int Number)> contents, string? description, int openings, string actor, CancellationToken ct)
    {
        CheckQuantity(openings);
        if (gang is < 0 or > 12) throw new AppException("Choose the box size.");
        if (contents.Count is 0 or > 12 || contents.Any(c => c.Number is < 1 or > 100 || Catalog.Devices.All(d => d.Code != c.Code))) throw new AppException("Choose what is in the opening.");
        if (gang > 0 && contents.Sum(c => c.Number) > gang) throw new AppException($"{contents.Sum(c => c.Number)} devices do not fit a {gang}-gang box.");
        var job = await ForReviewAsync(id, ct);
        var line = new ReviewLine
        {
            Room = Text.Cut(room, 120) ?? throw new AppException("Enter the room."), Gang = gang, Quantity = openings, Confirmed = true, AddedByChecker = true,
            Description = contents.Any(c => c.Code == Catalog.Other) ? Text.Cut(description, 200) ?? throw new AppException("Describe the item.") : ""
        };
        Opening.Fill(line, contents);
        if (job.Lines.Any(l => LineKey.Of(l) == LineKey.Of(line))) throw new AppException("That room already has this. Change its number instead.");
        line.Room = job.Lines.FirstOrDefault(l => Comparison.RoomKey(l.Room) == Comparison.RoomKey(line.Room))?.Room ?? line.Room;
        job.Lines.Add(line);
        Log(job, actor, $"Added {line.Room}, {await LabelAsync(line, ct)}: {openings}");
        await db.SaveChangesAsync(ct);
    }

    /// <summary>For when the programs called one room by two names: the counts are lined up under one name and compared again.</summary>
    public async Task RenameRoomAsync(int id, string from, string to, string actor, CancellationToken ct)
    {
        var name = Text.Cut(to, 120) ?? throw new AppException("Enter the room's name.");
        var job = await ForReviewAsync(id, ct);
        var key = Comparison.RoomKey(from);
        var target = Comparison.RoomKey(name);
        if (target.Length == 0) throw new AppException("Enter the room's name.");
        bool Is(string room) => Comparison.RoomKey(room) is var k && (k == key || k == target);
        if (job.Lines.All(l => Comparison.RoomKey(l.Room) != key)) throw new AppException("That room is no longer there. Reload the page.", 404);
        // Lines checked under both names hold two answers for one thing: add them up, and ask again.
        var combined = new List<(ReviewLine Line, List<int> Parts)>();
        foreach (var same in job.Lines.Where(l => Is(l.Room) && l.Confirmed).GroupBy(l => LineKey.Of(l) with { Room = "" }).Where(g => g.Count() > 1).ToList())
        {
            combined.Add((same.First(), same.Select(l => l.Quantity ?? 0).ToList()));
            foreach (var extra in same.Skip(1)) job.Lines.Remove(extra);
        }
        foreach (var l in job.Runs.SelectMany(r => r.Lines).Where(l => Is(l.Room))) l.Room = name;
        foreach (var l in job.Lines.Where(l => Is(l.Room))) l.Room = name;
        Comparison.Apply(job, Comparison.Compare(job.Runs));
        foreach (var (line, parts) in combined)
            (line.Quantity, line.Confirmed, line.Flag) = (parts.Sum(), false, $"Two checked lines were combined: {string.Join(" + ", parts)}. Confirm the total");
        Log(job, actor, $"Room \"{from}\" is now \"{name}\"");
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The checker says the count is right. Only then are the lists made.</summary>
    public async Task ApproveCountAsync(int id, TakeoffUser checker, bool acceptMissingCounts, CancellationToken ct)
    {
        var job = await ForReviewAsync(id, ct);
        MustBeChecker(checker);
        var open = job.Lines.Count(NeedsAnswer);
        if (open > 0) throw new AppException(open == 1 ? "1 flagged line still needs an answer." : $"{open} flagged lines still need an answer.");
        if (!job.Lines.Any(l => l.Quantity > 0)) throw new AppException("The count is empty.");
        var missing = job.Runs.Count(r => r.Status == RunStatus.Succeeded) < Comparison.Programs;
        if (missing && !acceptMissingCounts) throw new AppException("Fewer than three programs counted this job. Try the failed ones again, or tick the box to approve anyway.");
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
        if (job.SupplyHouse is null) throw new AppException("Choose the supply house first.");
        if (!job.Materials.Any(m => m.Quantity > 0)) throw new AppException("The material lists are empty.");
        var differs = ListCheck.Problems(job, job.Materials).Count > 0;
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

    public static bool NeedsAnswer(ReviewLine l) => !l.Confirmed && (l.Flag is not null || l.Quantity is null);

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

    private async Task<string> LabelAsync(ReviewLine l, CancellationToken ct) => Opening.Label(l, await db.Devices.AsNoTracking().ToDictionaryAsync(d => d.Code, ct));

    private static void CheckQuantity(decimal quantity)
    {
        if (quantity is < 0 or > 1_000_000 || decimal.Round(quantity, 2) != quantity) throw new AppException("Enter a number from 0 up.");
    }
}
