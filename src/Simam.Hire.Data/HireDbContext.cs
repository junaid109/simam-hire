// Built by Junaid Malik · Simam Digital
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Domain.Billing;
using Simam.Hire.Domain.Catalogue;
using Simam.Hire.Domain.Customers;
using Simam.Hire.Domain.Hires;
using Simam.Hire.Domain.Operations;

namespace Simam.Hire.Data;

/// <summary>
/// EF Core owns the schema (migrations) and the simple reads and writes. The heavy queries (availability,
/// utilisation, the invoicing run, credit notes, KPIs) are T-SQL stored procedures called through Dapper
/// (<see cref="Procedures.ProcedureGateway"/>). Index choices are explained in <c>docs/sql.md</c>.
/// </summary>
public class HireDbContext(DbContextOptions<HireDbContext> options) : DbContext(options)
{
    public const string HireSchema = "hire";
    public const string OpsSchema = "ops";

    public DbSet<Depot> Depots => Set<Depot>();

    public DbSet<EquipmentCategory> Categories => Set<EquipmentCategory>();

    public DbSet<EquipmentModel> Models => Set<EquipmentModel>();

    public DbSet<Asset> Assets => Set<Asset>();

    public DbSet<BulkStock> BulkStock => Set<BulkStock>();

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<Quote> Quotes => Set<Quote>();

    public DbSet<QuoteLine> QuoteLines => Set<QuoteLine>();

    public DbSet<Contract> Contracts => Set<Contract>();

    public DbSet<ContractLine> ContractLines => Set<ContractLine>();

    public DbSet<AssetMovement> AssetMovements => Set<AssetMovement>();

    public DbSet<DamageCharge> DamageCharges => Set<DamageCharge>();

    public DbSet<Invoice> Invoices => Set<Invoice>();

    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();

    public DbSet<CreditNote> CreditNotes => Set<CreditNote>();

    public DbSet<InvoiceRun> InvoiceRuns => Set<InvoiceRun>();

    public DbSet<AppUser> Users => Set<AppUser>();

    public DbSet<AuditEntry> AuditLog => Set<AuditEntry>();

    public DbSet<SystemSetting> Settings => Set<SystemSetting>();

    public DbSet<JobRun> JobRuns => Set<JobRun>();

    public DbSet<ProcedureTiming> ProcedureTimings => Set<ProcedureTiming>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        // Money is pounds and pence. Enums are stored by name so the T-SQL reads as English (Status = N'OnHire').
        configurationBuilder.Properties<decimal>().HavePrecision(12, 2);
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<string>().HaveMaxLength(200);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(HireSchema);

        // Paperwork numbers come from sequences, so two counters can never take the same number.
        modelBuilder.HasSequence<int>("QuoteNumbers").StartsAt(4100);
        modelBuilder.HasSequence<int>("ContractNumbers").StartsAt(10200);
        modelBuilder.HasSequence<int>("InvoiceNumbers").StartsAt(208000);
        modelBuilder.HasSequence<int>("CreditNoteNumbers").StartsAt(300);
        modelBuilder.HasSequence<int>("AccountNumbers").StartsAt(10040);

        ConfigureCatalogue(modelBuilder);
        ConfigureHires(modelBuilder);
        ConfigureBilling(modelBuilder);
        ConfigureOperations(modelBuilder);
    }

    private static void ConfigureCatalogue(ModelBuilder b)
    {
        b.Entity<Depot>(e =>
        {
            e.ToTable("Depots");
            e.Property(x => x.Code).HasMaxLength(5);
            e.HasIndex(x => x.Code).IsUnique();
        });

        b.Entity<EquipmentCategory>(e =>
        {
            e.ToTable("Categories");
            e.Property(x => x.Summary).HasMaxLength(400);
            e.Property(x => x.Slug).HasMaxLength(60);
            e.HasIndex(x => x.Slug).IsUnique();
        });

        b.Entity<EquipmentModel>(e =>
        {
            e.ToTable("Models");
            e.Property(x => x.Code).HasMaxLength(12);
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.Specifications).HasMaxLength(1000);
            e.Property(x => x.TicketRequired).HasMaxLength(40);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.CategoryId);
            e.HasOne(x => x.Category).WithMany(c => c.Models).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Asset>(e =>
        {
            e.ToTable("Assets");
            e.Property(x => x.AssetTag).HasMaxLength(16);
            e.Property(x => x.SerialNumber).HasMaxLength(40);
            e.HasIndex(x => x.AssetTag).IsUnique();

            // Availability counts the fleet per model and depot; the INCLUDE makes it a covering seek.
            e.HasIndex(x => new { x.ModelId, x.DepotId }).IncludeProperties(x => new { x.Status, x.NextInspectionDue });
            e.HasOne(x => x.Model).WithMany(m => m.Assets).HasForeignKey(x => x.ModelId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Depot).WithMany().HasForeignKey(x => x.DepotId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<BulkStock>(e =>
        {
            e.ToTable("BulkStock");
            e.HasIndex(x => new { x.ModelId, x.DepotId }).IsUnique().IncludeProperties(x => x.Quantity);
            e.HasOne(x => x.Model).WithMany().HasForeignKey(x => x.ModelId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Depot).WithMany().HasForeignKey(x => x.DepotId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Customer>(e =>
        {
            e.ToTable("Customers");
            e.Property(x => x.AccountNumber).HasMaxLength(10);
            e.Property(x => x.Postcode).HasMaxLength(10);
            e.Property(x => x.Phone).HasMaxLength(30);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.HasIndex(x => x.AccountNumber).IsUnique();
            e.HasIndex(x => x.Name);
            e.HasOne<Depot>().WithMany().HasForeignKey(x => x.HomeDepotId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureHires(ModelBuilder b)
    {
        b.Entity<Quote>(e =>
        {
            e.ToTable("Quotes");
            e.Property(x => x.Number).HasMaxLength(12);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => new { x.Status, x.DepotId });
            e.HasIndex(x => x.CustomerId);
            e.Ignore(x => x.NetTotal);
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Depot).WithMany().HasForeignKey(x => x.DepotId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.QuoteId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<QuoteLine>(e =>
        {
            e.ToTable("QuoteLines");
            e.HasOne(x => x.Model).WithMany().HasForeignKey(x => x.ModelId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Contract>(e =>
        {
            e.ToTable("Contracts");
            e.Property(x => x.Number).HasMaxLength(12);
            e.Property(x => x.SiteAddress).HasMaxLength(300);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.CustomerId);
            e.HasIndex(x => new { x.DepotId, x.Status }).IncludeProperties(x => new { x.HireStart, x.ExpectedEnd });
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Depot).WithMany().HasForeignKey(x => x.DepotId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Quote>().WithMany().HasForeignKey(x => x.QuoteId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Lines).WithOne(l => l.Contract).HasForeignKey(l => l.ContractId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ContractLine>(e =>
        {
            e.ToTable("ContractLines");

            // The availability and invoicing procedures only ever look at live lines. A filtered index keeps this
            // small (returned lines are most of the table after a year) and covers both procedures' reads.
            e.HasIndex(x => new { x.ModelId, x.Status })
                .HasDatabaseName("IX_ContractLines_Live")
                .HasFilter("[Status] IN (N'Reserved', N'OnHire', N'OffHired')")
                .IncludeProperties(x => new { x.ContractId, x.Quantity, x.OnHireDate, x.OffHireDate, x.InvoicedThrough });
            // The invoicing run reads every line that still has days to bill, including returned ones; once a
            // line is fully invoiced it drops out of this index for good.
            e.HasIndex(x => x.Status)
                .HasDatabaseName("IX_ContractLines_ToInvoice")
                .HasFilter("[FullyInvoiced] = 0")
                .IncludeProperties(x => new { x.ContractId, x.ModelId, x.AssetId, x.Quantity, x.DayRate, x.WeekRate, x.OnHireDate, x.OffHireDate, x.InvoicedThrough });
            e.HasIndex(x => x.AssetId);
            e.HasOne(x => x.Model).WithMany().HasForeignKey(x => x.ModelId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Movements).WithOne().HasForeignKey(m => m.ContractLineId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.DamageCharges).WithOne().HasForeignKey(d => d.ContractLineId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<AssetMovement>(e =>
        {
            e.ToTable("AssetMovements");
            e.Property(x => x.Notes).HasMaxLength(1000);
        });

        b.Entity<DamageCharge>(e =>
        {
            e.ToTable("DamageCharges");
            e.HasIndex(x => x.Status).HasFilter("[Status] = N'Raised'");
        });
    }

    private static void ConfigureBilling(ModelBuilder b)
    {
        b.Entity<Invoice>(e =>
        {
            e.ToTable("Invoices");
            e.Property(x => x.Number).HasMaxLength(12);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => new { x.CustomerId, x.IssuedOn });
            e.HasIndex(x => x.ContractId);
            e.HasIndex(x => x.InvoiceRunId);
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Contract>().WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<InvoiceRun>().WithMany().HasForeignKey(x => x.InvoiceRunId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.InvoiceId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.CreditNotes).WithOne(c => c.Invoice).HasForeignKey(c => c.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<InvoiceLine>(e =>
        {
            e.ToTable("InvoiceLines");
            e.Property(x => x.Description).HasMaxLength(300);
        });

        b.Entity<CreditNote>(e =>
        {
            e.ToTable("CreditNotes");
            e.Property(x => x.Number).HasMaxLength(12);
            e.Property(x => x.Reason).HasMaxLength(500);
            e.HasIndex(x => x.Number).IsUnique();
        });

        b.Entity<InvoiceRun>(e =>
        {
            e.ToTable("InvoiceRuns");
            e.Property(x => x.Message).HasMaxLength(1000);
        });
    }

    private static void ConfigureOperations(ModelBuilder b)
    {
        b.Entity<AppUser>(e =>
        {
            e.ToTable("Users", OpsSchema);
            e.HasIndex(x => x.Email).IsUnique();
            e.HasOne<Depot>().WithMany().HasForeignKey(x => x.DepotId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<AuditEntry>(e =>
        {
            e.ToTable("AuditLog", OpsSchema);
            e.Property(x => x.Action).HasMaxLength(60);
            e.Property(x => x.EntityType).HasMaxLength(40);
            e.Property(x => x.EntityId).HasMaxLength(40);
            e.Property(x => x.Summary).HasMaxLength(1000);
            e.HasIndex(x => x.At).IsDescending();
            e.HasIndex(x => new { x.EntityType, x.EntityId });
        });

        b.Entity<SystemSetting>(e =>
        {
            e.ToTable("Settings", OpsSchema);
            e.HasKey(x => x.Key);
            e.Property(x => x.Key).HasMaxLength(80);
            e.Property(x => x.Value).HasMaxLength(400);
            e.Property(x => x.Description).HasMaxLength(400);
        });

        b.Entity<JobRun>(e =>
        {
            e.ToTable("JobRuns", OpsSchema);
            e.Property(x => x.JobName).HasMaxLength(60);
            e.Property(x => x.Message).HasMaxLength(1000);
            e.HasIndex(x => new { x.JobName, x.StartedAt }).IsDescending(false, true);
        });

        b.Entity<ProcedureTiming>(e =>
        {
            e.ToTable("ProcedureTimings", OpsSchema);
            e.Property(x => x.Procedure).HasMaxLength(128);
            e.HasIndex(x => new { x.Procedure, x.At }).IncludeProperties(x => new { x.DurationMs, x.Rows, x.Failed });
        });
    }
}

