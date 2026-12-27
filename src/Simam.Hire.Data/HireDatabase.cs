// Built by Junaid Malik · Simam Digital
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Simam.Hire.Data.Procedures;

namespace Simam.Hire.Data;

/// <summary>Where the database lives and how the app registers its data access.</summary>
public static class HireDatabase
{
    /// <summary>
    /// This product's own LocalDB instance. It is created only by <c>scripts/setup-local-db.ps1</c>; nothing in the app
    /// or the tests creates, starts or stops it (the first connection starts it).
    /// </summary>
    public const string LocalDbInstance = "SimamHire";

    public const string DatabaseName = "SimamHire";

    public const string DefaultConnectionString =
        @"Server=(localdb)\SimamHire;Database=SimamHire;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=False";

    public static void ConfigureSqlServer(SqlServerDbContextOptionsBuilder sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        sql.MigrationsHistoryTable("__EFMigrationsHistory", HireDbContext.OpsSchema);
    }

    public static IServiceCollection AddHireData(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<HireDbContext>(options => options.UseSqlServer(connectionString, sql =>
        {
            ConfigureSqlServer(sql);
            sql.EnableRetryOnFailure(3);
        }));
        services.AddSingleton(new SqlConnectionFactory(connectionString));
        services.AddSingleton<ProcedureGateway>();
        services.AddScoped<IHireProcedures, HireProcedures>();
        services.AddScoped<PaperworkNumbers>();
        services.AddSingleton<DepotBookingLock>();
        services.AddScoped<Seeding.DemoDataSeeder>();
        return services;
    }
}

/// <summary>Lets <c>dotnet ef</c> build the context without starting the web app.</summary>
public sealed class DesignTimeHireDbContextFactory : IDesignTimeDbContextFactory<HireDbContext>
{
    public HireDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<HireDbContext>()
            .UseSqlServer(HireDatabase.DefaultConnectionString, HireDatabase.ConfigureSqlServer)
            .Options);
}

/// <summary>Hands out paperwork numbers from the database sequences.</summary>
public sealed class PaperworkNumbers(HireDbContext db)
{
    public Task<string> NextQuoteAsync(CancellationToken ct) => NextAsync("QuoteNumbers", "Q-", ct);

    public Task<string> NextContractAsync(CancellationToken ct) => NextAsync("ContractNumbers", "HC-", ct);

    public Task<string> NextAccountAsync(CancellationToken ct) => NextAsync("AccountNumbers", "C", ct);

    private async Task<string> NextAsync(string sequence, string prefix, CancellationToken ct)
    {
        var value = await Sequences.NextAsync(db, sequence, ct);
        return prefix == "C" ? $"C{value}" : $"{prefix}{value:000000}";
    }
}

/// <summary>
/// Draws the next number from a <c>hire</c> sequence. A plain command on the context's own connection and transaction:
/// EF's <c>SqlQueryRaw</c> wraps the SQL in a sub-query, where SQL Server does not allow <c>NEXT VALUE FOR</c>.
/// </summary>
public static class Sequences
{
    private static readonly HashSet<string> Known = ["QuoteNumbers", "ContractNumbers", "InvoiceNumbers", "CreditNoteNumbers", "AccountNumbers"];

    public static async Task<int> NextAsync(HireDbContext db, string sequence, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (!Known.Contains(sequence))
        {
            throw new ArgumentOutOfRangeException(nameof(sequence), sequence, "Not a hire sequence.");
        }

        var connection = db.Database.GetDbConnection();
        var opened = connection.State != System.Data.ConnectionState.Open;
        if (opened)
        {
            await db.Database.OpenConnectionAsync(ct);
        }

        try
        {
            await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // the name is checked against the known sequences above
            command.CommandText = $"SELECT NEXT VALUE FOR hire.{sequence};";
#pragma warning restore CA2100
            command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
            return Convert.ToInt32(await command.ExecuteScalarAsync(ct), System.Globalization.CultureInfo.InvariantCulture);
        }
        finally
        {
            if (opened)
            {
                await db.Database.CloseConnectionAsync();
            }
        }
    }
}
