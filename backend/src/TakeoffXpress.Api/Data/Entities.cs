using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace TakeoffXpress.Api.Data;

public enum UserRole { Admin, Checker }

public enum JobStatus
{
    /// <summary>Waiting for a person to look at it before any counting is paid for.</summary>
    Held,
    Queued, Counting,
    /// <summary>Counted: a checker corrects the count and approves it.</summary>
    Review,
    /// <summary>One program is turning the approved count into the rough and trim lists.</summary>
    Listing,
    /// <summary>The lists are made: a checker looks them over and approves them.</summary>
    ListReview,
    /// <summary>Approved by a checker; the lists are going out.</summary>
    Approved,
    Sent, Ordered, Rejected
}

public enum RunStatus { Pending, Succeeded, Failed }

/// <summary>The two orders of one quote: before drywall, and after drywall and paint.</summary>
public enum MaterialList { Rough, Trim }

/// <summary>One kind of opening: a box of a gang size with exactly what is in it, or a fixture location.</summary>
public interface IOpening
{
    string DeviceCode { get; set; }
    string Description { get; }
    int Gang { get; }
    string Contents { get; set; }
}

public class TakeoffUser : IdentityUser
{
    public string Name { get; set; } = "";
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>One branch of a supply house.</summary>
public class SupplyHouse
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Where the list to price is sent.</summary>
    public string Email { get; set; } = "";
    /// <summary>Who may send us plans: addresses, or whole domains written as @example.com, separated by commas.</summary>
    public string Senders { get; set; } = "";
    public decimal FeePercent { get; set; } = 2m;
    public decimal CheckerSharePercent { get; set; } = 50m;
    public bool IsActive { get; set; } = true;
}

public class Job
{
    public int Id { get; set; }
    public JobStatus Status { get; set; }
    public string? HoldReason { get; set; }
    public int? SupplyHouseId { get; set; }
    public SupplyHouse? SupplyHouse { get; set; }
    public string ProjectName { get; set; } = "";
    public string? ContractorName { get; set; }
    public string? ContractorEmail { get; set; }
    public string? SenderEmail { get; set; }
    public string? Message { get; set; }
    /// <summary>The mail service's message id, so a webhook delivered twice makes one job.</summary>
    public string? ExternalId { get; set; }
    public DateTime ReceivedAt { get; set; }

    // Job details for the material lists. An empty one makes its lines VERIFY.
    public string? JobAddress { get; set; }
    public DateOnly? QuoteDate { get; set; }
    public DateOnly? RoughDate { get; set; }
    public DateOnly? TrimDate { get; set; }
    public string? DeviceStyle { get; set; }
    public string? BoxType { get; set; }
    public string? WiringMethod { get; set; }
    public string? RecessedType { get; set; }
    public int? SquareFootage { get; set; }
    public string? FixturesBy { get; set; }

    /// <summary>Set while one server is counting this job or making its lists; another may take over after it passes.</summary>
    public DateTime? LeaseUntil { get; set; }
    public DateTime? CountedAt { get; set; }
    public DateTime? CheckersNotifiedAt { get; set; }

    public DateTime? CountApprovedAt { get; set; }
    /// <summary>What must be confirmed before ordering, one item a line.</summary>
    public string? ListNotes { get; set; }
    /// <summary>Which program made the lists.</summary>
    public string? ListModel { get; set; }
    public string? ListError { get; set; }

    public string? CheckerId { get; set; }
    public TakeoffUser? Checker { get; set; }
    public DateTime? ApprovedAt { get; set; }
    /// <summary>The checker approved knowing that fewer than three programs had counted.</summary>
    public bool ApprovedWithMissingCounts { get; set; }
    /// <summary>1 for the first approval; goes up each time a sent list is reopened and approved again.</summary>
    public int Revision { get; set; }
    public DateTime? SupplierSentAt { get; set; }
    public DateTime? ContractorSentAt { get; set; }
    public DateTime? NextSendAt { get; set; }
    public string? SendError { get; set; }

    public DateTime? OrderedAt { get; set; }
    public decimal? OrderAmount { get; set; }
    /// <summary>The percentages and amounts are kept as they were when the order was recorded.</summary>
    public decimal? FeePercent { get; set; }
    public decimal? CheckerSharePercent { get; set; }
    public decimal? Fee { get; set; }
    public decimal? CheckerFee { get; set; }
    public decimal? CompanyFee { get; set; }
    public DateTime? FeeReceivedAt { get; set; }
    public DateTime? CheckerPaidAt { get; set; }

    public DateTime UpdatedAt { get; set; }
    [Timestamp] public byte[] Version { get; set; } = [];

    public List<PlanFile> Files { get; set; } = [];
    public List<CountRun> Runs { get; set; } = [];
    public List<ReviewLine> Lines { get; set; } = [];
    public List<MaterialLine> Materials { get; set; } = [];
    public List<JobEvent> Events { get; set; } = [];

    public string Reference => $"TX-{Id}";
}

public class PlanFile
{
    public int Id { get; set; }
    public int JobId { get; set; }
    public string Name { get; set; } = "";
    public long Size { get; set; }
    /// <summary>A random name inside the plans folder; never made from anything a sender wrote.</summary>
    public string StoredName { get; set; } = "";
}

/// <summary>One program's own count of one job.</summary>
public class CountRun
{
    public int Id { get; set; }
    public int JobId { get; set; }
    public string Counter { get; set; } = "";
    public string? Model { get; set; }
    public RunStatus Status { get; set; }
    public string? Error { get; set; }
    public string? Notes { get; set; }
    public DateTime? FinishedAt { get; set; }
    public List<CountLine> Lines { get; set; } = [];
}

public class CountLine : IOpening
{
    public int Id { get; set; }
    public int CountRunId { get; set; }
    public string Room { get; set; } = "";
    public string DeviceCode { get; set; } = "";
    /// <summary>Only for devices outside the catalog.</summary>
    public string Description { get; set; } = "";
    /// <summary>1 to 6 for a gang box; 0 for a fixture or anything else without one, or when the plan does not show it.</summary>
    public int Gang { get; set; }
    /// <summary>What is in one opening, as "code:number" pairs. Empty when it is one of DeviceCode.</summary>
    public string Contents { get; set; } = "";
    public string? Sheet { get; set; }
    /// <summary>Openings, not devices: a 4-gang box with 4 switches is one.</summary>
    public int Quantity { get; set; }
    public bool Unsure { get; set; }
    public string? Note { get; set; }
}

/// <summary>The count the checker works on: one kind of opening in one room.</summary>
public class ReviewLine : IOpening
{
    public int Id { get; set; }
    public int JobId { get; set; }
    public string Room { get; set; } = "";
    public string DeviceCode { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>1 to 6 for a gang box; 0 for a fixture or anything else without one, or when the plan does not show it.</summary>
    public int Gang { get; set; }
    /// <summary>What is in one opening, as "code:number" pairs. Empty when it is one of DeviceCode.</summary>
    public string Contents { get; set; } = "";
    public string? Sheet { get; set; }
    /// <summary>Openings. Null when the programs disagree with no majority: the checker has to enter a number.</summary>
    public int? Quantity { get; set; }
    /// <summary>Why a person must look at this line. Null when all programs agree.</summary>
    public string? Flag { get; set; }
    public bool Confirmed { get; set; }
    public bool AddedByChecker { get; set; }
}

public class MaterialLine
{
    public int Id { get; set; }
    public int JobId { get; set; }
    /// <summary>From before the rough and trim lists. Nothing sets it now.</summary>
    public int? MaterialId { get; set; }
    /// <summary>Null only on lists made before rough and trim were separate.</summary>
    public MaterialList? List { get; set; }
    public int Sort { get; set; }
    /// <summary>One of the categories in MasterCommand; empty on a line the checker added.</summary>
    public string Category { get; set; } = "";
    /// <summary>The counted device this line is, so that code can check the list against the approved count.</summary>
    public string DeviceCode { get; set; } = "";
    public int Gang { get; set; }
    public string? Note { get; set; }
    public bool Verify { get; set; }
    public bool EstimateOnly { get; set; }
    public string Description { get; set; } = "";
    public string Unit { get; set; } = "ea";
    public decimal Calculated { get; set; }
    /// <summary>The checker's own number. Zero leaves the line out.</summary>
    public decimal? Override { get; set; }
    public decimal Quantity => Override ?? Calculated;
}

public class JobEvent
{
    public int Id { get; set; }
    public int JobId { get; set; }
    public DateTime At { get; set; }
    public string Actor { get; set; } = "";
    public string Text { get; set; } = "";
}

/// <summary>Something the programs count on a plan.</summary>
public class Device
{
    [Key] public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Hint { get; set; } = "";
    public int Sort { get; set; }
}
