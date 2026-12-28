using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace TakeoffXpress.Api.Data;

/// <summary>Every table, and the migration history, is in the "takeoff" schema, so the shared database's other applications are never touched.</summary>
public class TakeoffDbContext(DbContextOptions<TakeoffDbContext> options) : IdentityUserContext<TakeoffUser>(options)
{
    public const string Schema = "takeoff";

    public DbSet<SupplyHouse> SupplyHouses => Set<SupplyHouse>();
    public DbSet<Job> Jobs => Set<Job>();
    public DbSet<PlanFile> PlanFiles => Set<PlanFile>();
    public DbSet<CountRun> CountRuns => Set<CountRun>();
    public DbSet<CountLine> CountLines => Set<CountLine>();
    public DbSet<ReviewLine> ReviewLines => Set<ReviewLine>();
    public DbSet<MaterialLine> MaterialLines => Set<MaterialLine>();
    public DbSet<JobEvent> JobEvents => Set<JobEvent>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<Material> Materials => Set<Material>();
    public DbSet<RecipeLine> Recipes => Set<RecipeLine>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        b.Properties<DateTime>().HaveConversion<UtcConverter>();
        b.Properties<decimal>().HavePrecision(12, 2);
        b.Properties<UserRole>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<JobStatus>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<RunStatus>().HaveConversion<string>().HaveMaxLength(20);
    }

    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : v,
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);
        base.OnModelCreating(b);

        b.Entity<TakeoffUser>().Property(x => x.Name).HasMaxLength(100);
        b.Entity<SupplyHouse>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(150);
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.Email).HasMaxLength(254);
            e.Property(x => x.Senders).HasMaxLength(2000);
        });
        b.Entity<Job>(e =>
        {
            e.Ignore(x => x.Reference);
            e.Property(x => x.HoldReason).HasMaxLength(500);
            e.Property(x => x.ProjectName).HasMaxLength(200);
            e.Property(x => x.ContractorName).HasMaxLength(150);
            e.Property(x => x.ContractorEmail).HasMaxLength(254);
            e.Property(x => x.SenderEmail).HasMaxLength(254);
            e.Property(x => x.Message).HasMaxLength(4000);
            e.Property(x => x.ExternalId).HasMaxLength(200);
            e.HasIndex(x => x.ExternalId).IsUnique().HasFilter("[ExternalId] IS NOT NULL");
            e.HasIndex(x => x.Status);
            e.Property(x => x.SendError).HasMaxLength(500);
            e.HasOne(x => x.SupplyHouse).WithMany().HasForeignKey(x => x.SupplyHouseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Checker).WithMany().HasForeignKey(x => x.CheckerId).OnDelete(DeleteBehavior.Restrict);
            // Nothing goes out without an approval, whatever the code does.
            e.ToTable(t => t.HasCheckConstraint("CK_Jobs_ApprovedBeforeSent",
                "([Status] NOT IN ('Approved','Sent','Ordered') AND [SupplierSentAt] IS NULL AND [ContractorSentAt] IS NULL) OR ([ApprovedAt] IS NOT NULL AND [CheckerId] IS NOT NULL)"));
        });
        b.Entity<PlanFile>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(255);
            e.Property(x => x.StoredName).HasMaxLength(64);
        });
        b.Entity<CountRun>(e =>
        {
            e.Property(x => x.Counter).HasMaxLength(30);
            e.HasIndex(x => new { x.JobId, x.Counter }).IsUnique();
            e.Property(x => x.Model).HasMaxLength(100);
            e.Property(x => x.Error).HasMaxLength(500);
            e.Property(x => x.Notes).HasMaxLength(4000);
        });
        b.Entity<CountLine>(e =>
        {
            e.Property(x => x.Room).HasMaxLength(120);
            e.Property(x => x.DeviceCode).HasMaxLength(40);
            e.Property(x => x.Description).HasMaxLength(200);
            e.Property(x => x.Note).HasMaxLength(500);
        });
        b.Entity<ReviewLine>(e =>
        {
            e.Property(x => x.Room).HasMaxLength(120);
            e.Property(x => x.DeviceCode).HasMaxLength(40);
            e.Property(x => x.Description).HasMaxLength(200);
            e.Property(x => x.Flag).HasMaxLength(1000);
        });
        b.Entity<MaterialLine>(e =>
        {
            e.Ignore(x => x.Quantity);
            e.Property(x => x.Description).HasMaxLength(200);
            e.Property(x => x.Unit).HasMaxLength(10);
        });
        b.Entity<JobEvent>(e =>
        {
            e.Property(x => x.Actor).HasMaxLength(256);
            e.Property(x => x.Text).HasMaxLength(1000);
        });
        b.Entity<Device>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(40);
            e.Property(x => x.Name).HasMaxLength(80);
            e.Property(x => x.Hint).HasMaxLength(300);
            e.HasData(Catalog.Devices);
        });
        b.Entity<Material>(e =>
        {
            e.Property(x => x.Description).HasMaxLength(200);
            e.Property(x => x.Unit).HasMaxLength(10);
            e.HasData(Catalog.Materials);
        });
        b.Entity<RecipeLine>(e =>
        {
            e.HasKey(x => new { x.DeviceCode, x.MaterialId });
            e.HasOne<Device>().WithMany().HasForeignKey(x => x.DeviceCode);
            e.HasOne<Material>().WithMany().HasForeignKey(x => x.MaterialId);
            e.HasData(Catalog.Recipes);
        });
    }
}

/// <summary>For "dotnet ef" only. Adding a migration never connects to a database.</summary>
public class DesignTimeFactory : IDesignTimeDbContextFactory<TakeoffDbContext>
{
    public TakeoffDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<TakeoffDbContext>()
        .UseSqlServer("Server=localhost;Database=TakeoffXpress_Design;Trusted_Connection=True;TrustServerCertificate=True",
            o => o.MigrationsHistoryTable("__EFMigrationsHistory", TakeoffDbContext.Schema)).Options);
}
