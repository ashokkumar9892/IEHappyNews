using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace TakeoffXpress.Api.Data;

public enum UserRole { Admin, Checker }

public enum JobStatus
{
    /// <summary>Waiting for a person to look at it before any counting is paid for.</summary>
    Held,
    Queued, Counting, Review,
    /// <summary>Approved by a checker; the lists are going out.</summary>
    Approved,
    Sent, Ordered, Rejected
}

public enum RunStatus { Pending, Succeeded, Failed }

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

    /// <summary>Set while one server is counting this job; another may take over after it passes.</summary>
    public DateTime? LeaseUntil { get; set; }
    public DateTime? CountedAt { get; set; }
    public DateTime? CheckersNotifiedAt { get; set; }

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

public class CountLine
{
    public int Id { get; set; }
    public int CountRunId { get; set; }
    public string Room { get; set; } = "";
    public string DeviceCode { get; set; } = "";
    /// <summary>Only for devices outside the catalog.</summary>
    public string Description { get; set; } = "";
    public int Quantity { get; set; }
    public bool Unsure { get; set; }
    public string? Note { get; set; }
}

/// <summary>The count the checker works on: one device in one room.</summary>
public class ReviewLine
{
    public int Id { get; set; }
    public int JobId { get; set; }
    public string Room { get; set; } = "";
    public string DeviceCode { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>Null when the programs disagree with no majority: the checker has to enter a number.</summary>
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
    /// <summary>Null for a line that is not in the materials catalog.</summary>
    public int? MaterialId { get; set; }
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

public class Material
{
    public int Id { get; set; }
    public string Description { get; set; } = "";
    public string Unit { get; set; } = "ea";
    /// <summary>Sold in multiples of this: 250 for a 250 ft coil. Totals are rounded up to it.</summary>
    public decimal OrderMultiple { get; set; } = 1m;
}

/// <summary>How much of a material one device needs.</summary>
public class RecipeLine
{
    public string DeviceCode { get; set; } = "";
    public int MaterialId { get; set; }
    public decimal Quantity { get; set; }
}
