using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TakeoffXpress.Api.Data;

namespace TakeoffXpress.Api.Services;

/// <summary>The steps that happen by themselves: count new jobs, make the lists of approved counts, tell the checkers, send approved lists.</summary>
public class PipelineService(TakeoffDbContext db, IEnumerable<IPlanCounter> counters, PlanStore store, ITakeoffMailSender mail, TakeoffSettings settings, TimeProvider clock, ILogger<PipelineService> logger)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private static readonly TimeSpan CountLimit = TimeSpan.FromMinutes(40), Lease = TimeSpan.FromMinutes(60);

    /// <summary>Counts the oldest waiting job. Returns false when there is none.</summary>
    public async Task<bool> CountNextAsync(CancellationToken ct = default)
    {
        var now = Now;
        var waiting = db.Jobs.Where(j => j.Status == JobStatus.Queued || (j.Status == JobStatus.Counting && j.LeaseUntil < now));
        if (await waiting.OrderBy(j => j.Id).Select(j => (int?)j.Id).FirstOrDefaultAsync(ct) is not { } id) return false;
        var until = now + Lease;
        if (await waiting.Where(j => j.Id == id).ExecuteUpdateAsync(s => s.SetProperty(j => j.Status, JobStatus.Counting).SetProperty(j => j.LeaseUntil, until), ct) == 0) return true;
        try
        {
            await CountAsync(id, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Shutting down: let the next start pick it up at once.
            await db.Jobs.Where(j => j.Id == id && j.Status == JobStatus.Counting && j.LeaseUntil == until)
                .ExecuteUpdateAsync(s => s.SetProperty(j => j.Status, JobStatus.Queued), CancellationToken.None);
            throw;
        }
        return true;
    }

    private async Task CountAsync(int id, CancellationToken ct)
    {
        var job = await db.Jobs.Include(j => j.Lines).FirstAsync(j => j.Id == id, ct);
        PlanSet? plans = null;
        CountException? unreadable = null;
        try { plans = await OpenAsync(id, ct); }
        catch (CountException e) { unreadable = e; }
        if (plans is not null) job.Sheets = JsonSerializer.Serialize(plans.Sheets);

        var runs = await db.CountRuns.Include(r => r.Lines).Where(r => r.JobId == id).ToListAsync(ct);
        var todo = new Dictionary<Task<CountResult>, CountRun>();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(CountLimit);
        foreach (var counter in counters)
        {
            var run = runs.FirstOrDefault(r => r.Counter == counter.Name);
            if (run is null) db.CountRuns.Add(run = new CountRun { JobId = id, Counter = counter.Name });
            else if (run.Status == RunStatus.Succeeded) continue;
            (run.Status, run.Model, run.Error) = (RunStatus.Pending, counter.Model, null);
            todo.Add(!counter.IsConfigured ? Task.FromException<CountResult>(new CountException("Not set up yet: it has no API key."))
                : plans is null ? Task.FromException<CountResult>(unreadable!) : Task.Run(() => counter.CountAsync(job, plans, limit.Token), ct), run);
        }
        // Each count is saved as soon as it arrives, so a restart never pays for it twice.
        await foreach (var done in Task.WhenEach(todo.Keys))
        {
            var run = todo[done];
            run.FinishedAt = Now;
            try
            {
                var result = await done;
                (run.Status, run.Symbols, run.Lines) = (RunStatus.Succeeded, JsonSerializer.Serialize(result.Symbols), result.Totals.Select(t => new CountLine { DeviceCode = t.Key, Quantity = t.Value }).ToList());
                var wrong = result.Mismatches.Count == 0 ? null : $"Its symbol list and its totals do not match, even after it counted again:\n{string.Join('\n', result.Mismatches.Select(m => "- " + m))}\n";
                run.Notes = Text.Cut(wrong + result.Notes, 4000);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                if (e is not CountException) logger.LogError(e, "{Counter} failed to count TakeoffXpress job {Job}", run.Counter, id);
                (run.Status, run.Error) = (RunStatus.Failed, Text.Cut(e switch
                {
                    CountException => e.Message,
                    OperationCanceledException => "It took too long.",
                    _ => "It could not be reached or gave an error. The server log has the details."
                }, 500));
            }
            await db.SaveChangesAsync(ct);
        }

        // The checker fills in every number. Nothing is suggested, because the programs can all miss the same thing.
        foreach (var item in Catalog.Items.Where(i => job.Lines.All(l => l.DeviceCode != i.Code))) job.Lines.Add(new ReviewLine { DeviceCode = item.Code });
        (job.Status, job.LeaseUntil, job.CountedAt, job.UpdatedAt) = (JobStatus.Review, null, Now, Now);
        runs = await db.CountRuns.Where(r => r.JobId == id).ToListAsync(ct);
        job.Events.Add(new JobEvent { At = Now, Actor = "system", Text = Text.Cut($"Counted by {runs.Count(r => r.Status == RunStatus.Succeeded)} of {JobService.Programs} programs" + (plans is null ? "" : $", from {string.Join("; ", plans.Sheets.Select(s => s.Name))}"), 1000)! });
        await db.SaveChangesAsync(ct);
    }

    private async Task<PlanSet> OpenAsync(int id, CancellationToken ct)
    {
        var plans = new List<PlanDocument>();
        foreach (var f in await db.PlanFiles.AsNoTracking().Where(f => f.JobId == id).OrderBy(f => f.Id).ToListAsync(ct)) plans.Add(new PlanDocument(f.Name, await store.ReadAsync(f.StoredName, ct)));
        return PlanSet.Open(plans);
    }

    /// <summary>Has one program turn the oldest approved count into the rough and trim lists. Returns false when there is none.</summary>
    public async Task<bool> ListNextAsync(CancellationToken ct = default)
    {
        var now = Now;
        var waiting = db.Jobs.Where(j => j.Status == JobStatus.Listing && (j.LeaseUntil == null || j.LeaseUntil < now));
        if (await waiting.OrderBy(j => j.Id).Select(j => (int?)j.Id).FirstOrDefaultAsync(ct) is not { } id) return false;
        var until = now + Lease;
        if (await waiting.Where(j => j.Id == id).ExecuteUpdateAsync(s => s.SetProperty(j => j.LeaseUntil, until), ct) == 0) return true;
        db.ChangeTracker.Clear();
        var job = await db.Jobs.Include(j => j.Lines).Include(j => j.Materials).AsSplitQuery().FirstAsync(j => j.Id == id, ct);
        MaterialResult? best = null;
        List<string> Wrong(MaterialResult r) => [.. ListCheck.Problems(job, r.Lines, r.Facts), .. MasterCommand.OpenPoints(r)];
        var errors = new List<string>();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(CountLimit);
        try
        {
            PlanSet? plans = null;
            try { plans = await OpenAsync(id, ct); }
            catch (CountException e) { errors.Add(e.Message); }
            // One program makes the lists. The next is asked only if it fails.
            foreach (var counter in counters.Where(c => c.IsConfigured && plans is not null))
            {
                try
                {
                    best = await counter.BuildListAsync(job, plans!, [], limit.Token);
                    job.ListModel = $"{counter.Name} ({counter.Model})";
                    if (Wrong(best) is { Count: > 0 } problems)
                    {
                        // One more try, told exactly what does not add up. The better answer is kept, and people see what is left.
                        var second = await counter.BuildListAsync(job, plans!, problems, limit.Token);
                        if (Wrong(second).Count <= problems.Count) best = second;
                    }
                }
                catch (Exception e) when (!ct.IsCancellationRequested)
                {
                    if (e is not CountException) logger.LogError(e, "{Counter} failed to make the lists of TakeoffXpress job {Job}", counter.Name, id);
                    errors.Add($"{counter.Name}: {(e is CountException ? e.Message : e is OperationCanceledException ? "It took too long." : "It could not be reached or gave an error.")}");
                }
                if (best is not null) break;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Shutting down: let the next start pick it up at once.
            await db.Jobs.Where(j => j.Id == id && j.Status == JobStatus.Listing && j.LeaseUntil == until).ExecuteUpdateAsync(s => s.SetProperty(j => j.LeaseUntil, (DateTime?)null), CancellationToken.None);
            throw;
        }
        if (best is not null)
        {
            job.Materials.Clear();
            job.Materials.AddRange(best.Lines);
            job.ListNotes = best.Notes;
            job.ListFacts = JsonSerializer.Serialize(best.Facts);
        }
        (job.Status, job.LeaseUntil, job.UpdatedAt) = (JobStatus.ListReview, null, Now);
        job.ListError = best is not null ? null : errors.Count > 0 ? Text.Cut(string.Join(" ", errors), 500) : "No program has an API key yet.";
        job.Events.Add(new JobEvent { At = Now, Actor = "system", Text = best is null ? "The rough and trim lists could not be made" : $"Rough and trim lists made by {job.ListModel}" });
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task NotifyCheckersAsync(CancellationToken ct = default)
    {
        var jobs = await db.Jobs.Include(j => j.Lines).Include(j => j.Runs).Include(j => j.SupplyHouse).AsSplitQuery()
            .Where(j => j.Status == JobStatus.Review && j.CountedAt != null && j.CheckersNotifiedAt == null).ToListAsync(ct);
        if (jobs.Count == 0) return;
        var checkers = await db.Users.Where(u => u.Role == UserRole.Checker && u.IsActive).Select(u => u.Email!).ToListAsync(ct);
        foreach (var job in jobs)
        {
            var text = $"{job.ProjectName} from {job.SupplyHouse?.Name ?? "an unknown sender"} is counted and waiting for you.\n\nCheck the whole plan and fill in the approved numbers. " +
                       $"{job.Runs.Count(r => r.Status == RunStatus.Succeeded)} of {JobService.Programs} programs counted it.\n\n{settings.PublicUrl}/jobs/{job.Id}\n";
            var html = $"<p style=\"font-family:Arial,sans-serif;white-space:pre-line\">{System.Net.WebUtility.HtmlEncode(text)}</p>";
            job.CheckersNotifiedAt = Now;
            await db.SaveChangesAsync(ct); // first, so a mail problem never sends the same notice over and over
            foreach (var to in checkers)
                try { await mail.SendAsync(new Mail(to, $"Ready to check: {job.ProjectName} ({job.Reference})", text, html), ct); }
                catch (Exception e) when (e is not OperationCanceledException) { logger.LogError(e, "Could not tell a checker about TakeoffXpress job {Job}", job.Id); }
        }
    }

    /// <summary>Sends the lists of approved jobs. A list that fails is tried again; one that went out is not sent twice.</summary>
    public async Task SendApprovedAsync(CancellationToken ct = default)
    {
        var now = Now;
        foreach (var id in await db.Jobs.Where(j => j.Status == JobStatus.Approved && j.NextSendAt <= now).OrderBy(j => j.Id).Select(j => j.Id).ToListAsync(ct))
        {
            // Taking the job moves its next try ahead, so another server does not send it too.
            if (await db.Jobs.Where(j => j.Id == id && j.Status == JobStatus.Approved && j.NextSendAt <= now).ExecuteUpdateAsync(s => s.SetProperty(j => j.NextSendAt, now.AddMinutes(5)), ct) == 0) continue;
            db.ChangeTracker.Clear();
            var job = await db.Jobs.Include(j => j.SupplyHouse).Include(j => j.Lines).Include(j => j.Materials).AsSplitQuery().FirstAsync(j => j.Id == id, ct);
            try
            {
                if (job.SupplierSentAt is null)
                {
                    await mail.SendAsync(Lists.SupplyHouseMail(job), ct);
                    job.SupplierSentAt = Now;
                    job.Events.Add(new JobEvent { At = Now, Actor = "system", Text = $"List to price sent to {job.SupplyHouse!.Email}" });
                    await db.SaveChangesAsync(ct);
                }
                if (job.ContractorEmail is not null && job.ContractorSentAt is null)
                {
                    await mail.SendAsync(Lists.ContractorMail(job), ct);
                    job.ContractorSentAt = Now;
                    job.Events.Add(new JobEvent { At = Now, Actor = "system", Text = $"Quantities sent to {job.ContractorEmail}" });
                }
                (job.Status, job.SendError, job.NextSendAt, job.UpdatedAt) = (JobStatus.Sent, null, null, Now);
            }
            catch (Exception e) when (e is not (OperationCanceledException or DbUpdateException))
            {
                logger.LogError(e, "Could not send the lists of TakeoffXpress job {Job}; it will try again", id);
                job.SendError = Text.Cut(e.Message, 500);
            }
            await db.SaveChangesAsync(ct);
        }
    }
}

public class PipelineWorker(IServiceScopeFactory scopes, TakeoffConfig config, ILogger<PipelineWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!config.GetValue("Worker:Enabled", true)) return;
        // Separate loops, so a long count never holds up a list or sending.
        await Task.WhenAll(
            LoopAsync(async p => { while (await p.CountNextAsync(ct)) { } }, ct),
            LoopAsync(async p => { while (await p.ListNextAsync(ct)) { } }, ct),
            LoopAsync(async p => { await p.NotifyCheckersAsync(ct); await p.SendApprovedAsync(ct); }, ct));
    }

    private async Task LoopAsync(Func<PipelineService, Task> step, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(config.GetValue("Worker:IntervalSeconds", 15)));
        try
        {
            do
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    await step(scope.ServiceProvider.GetRequiredService<PipelineService>());
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    logger.LogError(e, "The TakeoffXpress worker failed; it will try again");
                }
            } while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException) { /* shutting down */ }
    }
}
