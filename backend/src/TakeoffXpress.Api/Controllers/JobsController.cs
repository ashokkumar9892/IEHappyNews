using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TakeoffXpress.Api.Data;
using TakeoffXpress.Api.Services;

namespace TakeoffXpress.Api.Controllers;

public record DetailsRequest(int? SupplyHouseId, string ProjectName, string? ContractorName, string? ContractorEmail, string? JobAddress, DateOnly? QuoteDate, DateOnly? RoughDate, DateOnly? TrimDate,
    string? DeviceStyle, string? BoxType, string? WiringMethod, string? RecessedType, int? SquareFootage, string? FixturesBy);
public record QuantityRequest(int Quantity);
public record DeviceNumber(string Device, int Number);
public record NewLineRequest(string Room, int Gang, List<DeviceNumber> Contents, string? Description, int Quantity);
public record RenameRequest(string From, string To);
public record MaterialQuantityRequest(decimal? Quantity);
public record NewMaterialRequest(MaterialList List, string Description, string? Unit, decimal Quantity);
public record ApproveCountRequest(bool AcceptMissingCounts);
public record ApproveRequest(bool AcceptDifferences);
public record OrderRequest(decimal Amount);
public record DoneRequest(bool Done);

[ApiController, Route("api/takeoff/jobs"), Authorize(Policy = Policies.Staff), ValidateCsrf, ApiExplorerSettings(IgnoreApi = true)]
public class JobsController(TakeoffDbContext db, JobService jobs, IntakeService intake, PlanStore store, CurrentUser current) : ControllerBase
{
    private async Task<string> Actor() => (await current.RequireAsync()).Email!;

    /// <summary>The log of every job. A checker sees the money of the jobs they approved, and only their own share of it.</summary>
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var me = await current.RequireAsync();
        var admin = me.Role == UserRole.Admin;
        var rows = await db.Jobs.AsNoTracking().OrderByDescending(j => j.Id).Take(1000).Select(j => new
        {
            j.Id, j.Status, j.ProjectName, j.ContractorName, SupplyHouse = j.SupplyHouse == null ? null : j.SupplyHouse.Name, j.ReceivedAt, j.ApprovedAt, Checker = j.Checker == null ? null : j.Checker.Name,
            j.HoldReason, j.SendError, j.OrderedAt, OrderAmount = admin ? j.OrderAmount : null, Fee = admin ? j.Fee : null, CompanyFee = admin ? j.CompanyFee : null,
            FeeReceivedAt = admin ? j.FeeReceivedAt : null, CheckerFee = admin || j.CheckerId == me.Id ? j.CheckerFee : null, CheckerPaidAt = admin || j.CheckerId == me.Id ? j.CheckerPaidAt : null
        }).ToListAsync(ct);
        // Summed over every job, not just the rows above.
        var ordered = db.Jobs.Where(j => j.Status == JobStatus.Ordered);
        var mine = admin ? ordered : ordered.Where(j => j.CheckerId == me.Id);
        return Ok(new
        {
            Jobs = rows,
            Owed = new
            {
                BySupplyHouses = admin ? await ordered.Where(j => j.FeeReceivedAt == null).SumAsync(j => j.Fee, ct) : null,
                ToCheckers = await mine.Where(j => j.CheckerPaidAt == null).SumAsync(j => j.CheckerFee, ct) ?? 0,
                PaidToCheckers = await mine.Where(j => j.CheckerPaidAt != null).SumAsync(j => j.CheckerFee, ct) ?? 0,
                CompanyShare = admin ? await ordered.SumAsync(j => j.CompanyFee, ct) : null
            }
        });
    }

    /// <summary>
    /// One piece of a plan file. The website's host refuses requests over about 8 MB, so the browser sends files in pieces and then
    /// names them when it creates the job. A piece sent again replaces itself.
    /// </summary>
    [HttpPost("uploads/{upload:guid}"), RequestSizeLimit(6_000_000)]
    public async Task<IActionResult> Upload(Guid upload, [FromQuery] long offset, CancellationToken ct)
    {
        using var piece = new MemoryStream();
        await Request.Body.CopyToAsync(piece, ct);
        await store.AddPieceAsync((await current.RequireAsync()).Id, upload, offset, piece.ToArray(), ct);
        return NoContent();
    }

    [HttpPost, RequestSizeLimit(60_000_000), RequestFormLimits(MultipartBodyLengthLimit = 60_000_000)]
    public async Task<IActionResult> Create([FromForm] int supplyHouseId, [FromForm] string projectName, [FromForm] string? contractorName, [FromForm] string? contractorEmail,
        [FromForm] List<IFormFile> files, [FromForm] List<Guid> uploads, [FromForm] List<string> uploadNames, CancellationToken ct)
    {
        var plans = new List<IncomingFile>();
        foreach (var f in files)
        {
            using var memory = new MemoryStream();
            await f.CopyToAsync(memory, ct);
            plans.Add(new IncomingFile(f.FileName, memory.ToArray()));
        }
        if (uploads.Count != uploadNames.Count || uploads.Count > 50) throw new AppException("The upload is incomplete. Please try again.");
        var me = await current.RequireAsync();
        for (var i = 0; i < uploads.Count; i++) plans.Add(new IncomingFile(uploadNames[i], await store.ReadUploadAsync(me.Id, uploads[i], ct)));
        if (plans.Sum(p => (long)p.Content.Length) > PlanStore.MostBytes) throw new AppException("The plans are over 60 MB together. Leave out sheets that are not electrical.");
        var job = await intake.CreateAsync(supplyHouseId, projectName, contractorName, contractorEmail, plans, me.Email!, ct);
        foreach (var u in uploads) store.DeleteUpload(me.Id, u);
        return Ok(new { job.Id });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var me = await current.RequireAsync();
        var admin = me.Role == UserRole.Admin;
        var j = await jobs.LoadAsync(id, ct);
        var sort = await db.Devices.AsNoTracking().ToDictionaryAsync(d => d.Code, ct);
        var counts = j.Runs.Where(r => r.Status == RunStatus.Succeeded).ToDictionary(r => r.Counter, r => r.Lines.GroupBy(LineKey.Of).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity)));
        return Ok(new
        {
            j.Id, j.Reference, j.Status, j.HoldReason, j.SupplyHouseId, SupplyHouse = j.SupplyHouse?.Name, SupplyHouseEmail = j.SupplyHouse?.Email, j.ProjectName, j.ContractorName, j.ContractorEmail,
            j.SenderEmail, j.Message, j.ReceivedAt, j.ApprovedAt, Checker = j.Checker?.Name, j.Revision, j.SupplierSentAt, j.ContractorSentAt, j.SendError, j.OrderedAt,
            j.JobAddress, j.QuoteDate, j.RoughDate, j.TrimDate, j.DeviceStyle, j.BoxType, j.WiringMethod, j.RecessedType, j.SquareFootage, j.FixturesBy, j.CountApprovedAt, j.ListNotes, j.ListModel, j.ListError,
            OrderAmount = admin ? j.OrderAmount : null, Fee = admin ? j.Fee : null, CompanyFee = admin ? j.CompanyFee : null, FeeReceivedAt = admin ? j.FeeReceivedAt : null,
            CheckerFee = admin || j.CheckerId == me.Id ? j.CheckerFee : null, CheckerPaidAt = admin || j.CheckerId == me.Id ? j.CheckerPaidAt : null,
            Files = j.Files.Select(f => new { f.Id, f.Name, f.Size }),
            Runs = j.Runs.OrderBy(r => r.Counter, StringComparer.Ordinal).Select(r => new { r.Counter, r.Model, r.Status, r.Error, r.Notes }),
            Lines = j.Lines.OrderBy(l => l.Room, StringComparer.OrdinalIgnoreCase).ThenByDescending(l => l.Gang).ThenBy(l => sort[l.DeviceCode].Sort).Select(l => new
            {
                l.Id, l.Room, l.Gang, l.Sheet, Setup = Opening.Contents(l, sort), Items = Opening.Items(l).Select(i => new { Device = Opening.Name(i.Code, l.Description, sort), i.Number }),
                l.Quantity, l.Flag, l.Confirmed, l.AddedByChecker, NeedsAnswer = JobService.NeedsAnswer(l),
                Counts = counts.ToDictionary(c => c.Key, c => c.Value.GetValueOrDefault(LineKey.Of(l)))
            }),
            Materials = Lists.Ordered(j.Materials).Select(m => new { m.Id, m.List, Category = MasterCommand.Categories.GetValueOrDefault(m.Category), m.Description, m.Unit, m.Note, m.Verify, m.EstimateOnly, m.Calculated, m.Override, m.Quantity }),
            Problems = j.Status == JobStatus.ListReview && j.Materials.Count > 0 ? ListCheck.Problems(j, j.Materials) : [],
            // The history has order amounts in it, which are not the checker's business.
            Events = j.Events.Where(e => admin || j.OrderedAt is null || e.At < j.OrderedAt).OrderByDescending(e => e.Id).Select(e => new { e.At, e.Actor, e.Text })
        });
    }

    [HttpGet("{id:int}/files/{fileId:int}")]
    public async Task<IActionResult> Plan(int id, int fileId, CancellationToken ct)
    {
        var f = await db.PlanFiles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == fileId && x.JobId == id, ct) ?? throw new AppException("File not found.", 404);
        if (!System.IO.File.Exists(store.PathOf(f.StoredName))) throw new AppException("The plan file is missing from storage.", 404);
        Response.Headers.ContentDisposition = new Microsoft.Net.Http.Headers.ContentDispositionHeaderValue("inline") { FileNameStar = f.Name }.ToString();
        return PhysicalFile(Path.GetFullPath(store.PathOf(f.StoredName)), "application/pdf", enableRangeProcessing: true);
    }

    /// <summary>The lists as they are now, to look at before approving.</summary>
    [HttpGet("{id:int}/lists/{which:regex(^(supply-house|contractor|count)$)}")]
    public async Task<IActionResult> Download(int id, string which, CancellationToken ct)
    {
        var job = await jobs.LoadAsync(id, ct);
        var devices = await db.Devices.AsNoTracking().ToDictionaryAsync(d => d.Code, ct);
        return which switch
        {
            "count" => File(Lists.ForCount(job, devices), Lists.ExcelType, $"{job.Reference}-count.xlsx"),
            "contractor" => File(Lists.ForContractor(job, devices), Lists.ExcelType, Lists.FileName(job, false)),
            _ => File(Lists.ForSupplyHouse(job), Lists.ExcelType, Lists.FileName(job, true))
        };
    }

    private async Task<IActionResult> Do(Func<string, Task> action)
    {
        await action(await Actor());
        return NoContent();
    }

    [HttpPut("{id:int}")] public Task<IActionResult> Details(int id, DetailsRequest r, CancellationToken ct) => Do(a => jobs.UpdateDetailsAsync(id, r.SupplyHouseId, r.ProjectName, r.ContractorName, r.ContractorEmail,
        new JobDetails(r.JobAddress, r.QuoteDate, r.RoughDate, r.TrimDate, r.DeviceStyle, r.BoxType, r.WiringMethod, r.RecessedType, r.SquareFootage, r.FixturesBy), a, ct));
    [HttpPost("{id:int}/release")] public Task<IActionResult> Release(int id, CancellationToken ct) => Do(a => jobs.ReleaseAsync(id, a, ct));
    [HttpPost("{id:int}/reject")] public Task<IActionResult> Reject(int id, CancellationToken ct) => Do(a => jobs.RejectAsync(id, a, ct));
    [HttpPost("{id:int}/retry")] public Task<IActionResult> Retry(int id, CancellationToken ct) => Do(a => jobs.RetryAsync(id, a, ct));

    // The count, the materials and the approval belong to the checker.
    [HttpPut("{id:int}/lines/{lineId:int}"), Authorize(Policy = Policies.Checker)]
    public Task<IActionResult> SetLine(int id, int lineId, QuantityRequest r, CancellationToken ct) => Do(a => jobs.SetLineAsync(id, lineId, r.Quantity, a, ct));
    [HttpPost("{id:int}/lines"), Authorize(Policy = Policies.Checker)]
    public Task<IActionResult> AddLine(int id, NewLineRequest r, CancellationToken ct) => Do(a => jobs.AddLineAsync(id, r.Room, r.Gang, r.Contents.Select(c => (c.Device, c.Number)).ToList(), r.Description, r.Quantity, a, ct));
    [HttpPost("{id:int}/rooms/rename"), Authorize(Policy = Policies.Checker)]
    public Task<IActionResult> Rename(int id, RenameRequest r, CancellationToken ct) => Do(a => jobs.RenameRoomAsync(id, r.From, r.To, a, ct));
    [HttpPut("{id:int}/materials/{lineId:int}"), Authorize(Policy = Policies.Checker)]
    public Task<IActionResult> SetMaterial(int id, int lineId, MaterialQuantityRequest r, CancellationToken ct) => Do(a => jobs.SetMaterialAsync(id, lineId, r.Quantity, a, ct));
    [HttpPost("{id:int}/materials"), Authorize(Policy = Policies.Checker)]
    public Task<IActionResult> AddMaterial(int id, NewMaterialRequest r, CancellationToken ct) => Do(a => jobs.AddMaterialAsync(id, r.List, r.Description, r.Unit ?? "ea", r.Quantity, a, ct));
    [HttpPost("{id:int}/count/approve"), Authorize(Policy = Policies.Checker)]
    public async Task<IActionResult> ApproveCount(int id, ApproveCountRequest r, CancellationToken ct)
    {
        await jobs.ApproveCountAsync(id, await current.RequireAsync(), r.AcceptMissingCounts, ct);
        return NoContent();
    }
    [HttpPost("{id:int}/count/reopen"), Authorize(Policy = Policies.Checker)] public Task<IActionResult> ReopenCount(int id, CancellationToken ct) => Do(a => jobs.ReopenCountAsync(id, a, ct));
    [HttpPost("{id:int}/lists/rebuild"), Authorize(Policy = Policies.Checker)] public Task<IActionResult> Rebuild(int id, CancellationToken ct) => Do(a => jobs.RebuildListsAsync(id, a, ct));
    [HttpPost("{id:int}/approve"), Authorize(Policy = Policies.Checker)]
    public async Task<IActionResult> Approve(int id, ApproveRequest r, CancellationToken ct)
    {
        await jobs.ApproveAsync(id, await current.RequireAsync(), r.AcceptDifferences, ct);
        return NoContent();
    }
    [HttpPost("{id:int}/reopen"), Authorize(Policy = Policies.Checker)] public Task<IActionResult> Reopen(int id, CancellationToken ct) => Do(a => jobs.ReopenAsync(id, a, ct));

    [HttpPut("{id:int}/order"), Authorize(Policy = Policies.Admin)] public Task<IActionResult> Order(int id, OrderRequest r, CancellationToken ct) => Do(a => jobs.RecordOrderAsync(id, r.Amount, a, ct));
    [HttpPut("{id:int}/fee-received"), Authorize(Policy = Policies.Admin)] public Task<IActionResult> FeeReceived(int id, DoneRequest r, CancellationToken ct) => Do(a => jobs.SetPaidAsync(id, false, r.Done, a, ct));
    [HttpPut("{id:int}/checker-paid"), Authorize(Policy = Policies.Admin)] public Task<IActionResult> CheckerPaid(int id, DoneRequest r, CancellationToken ct) => Do(a => jobs.SetPaidAsync(id, true, r.Done, a, ct));
}
