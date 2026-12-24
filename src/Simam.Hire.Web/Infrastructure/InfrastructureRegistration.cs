// Built by Junaid Malik · Simam Digital
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Data;
using Simam.Hire.Data.Seeding;
using Simam.Hire.Web.Infrastructure.Jobs;

namespace Simam.Hire.Web.Infrastructure;

public static partial class InfrastructureRegistration
{
    public static IServiceCollection AddHireInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RouteOptions>(o =>
        {
            o.LowercaseUrls = true;
            o.LowercaseQueryStrings = false;
        });
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddScoped<AuditTrail>();
        services.AddScoped<SettingsStore>();

        services.AddScoped<IHireJob, QuoteExpiryJob>();
        services.AddScoped<IHireJob, OverdueHireCheckJob>();
        services.AddScoped<IHireJob, InspectionDueJob>();
        services.AddScoped<IHireJob, TimingRetentionJob>();
        services.AddSingleton<JobRunner>();
        if (configuration.GetValue("Jobs:Enabled", true))
        {
            services.AddHostedService<JobScheduler>();
        }

        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", tags: ["sql"])
            .AddCheck<ProceduresHealthCheck>("stored-procedures", tags: ["sql"])
            .AddCheck<JobsHealthCheck>("background-jobs", tags: ["jobs"]);
        return services;
    }

    /// <summary>
    /// In Development: applies migrations (which also install the stored procedures) and seeds the demo data into an
    /// empty database. The LocalDB instance itself is only ever created by <c>scripts/setup-local-db.ps1</c>.
    /// </summary>
    public static async Task PrepareDatabaseAsync(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var migrate = app.Configuration.GetValue("Database:MigrateOnStartup", false);
        var seed = app.Configuration.GetValue("Database:SeedDemoData", false);
        if (!migrate && !seed)
        {
            return;
        }

        await using var scope = app.Services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Simam.Hire.Startup");
        try
        {
            var db = scope.ServiceProvider.GetRequiredService<HireDbContext>();
            if (migrate)
            {
                await db.Database.MigrateAsync();
            }

            if (seed)
            {
                await scope.ServiceProvider.GetRequiredService<DemoDataSeeder>().SeedIfEmptyAsync(CancellationToken.None);
            }
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            LogDatabaseUnavailable(logger, HireDatabase.LocalDbInstance, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Critical,
        Message = "Could not prepare the database. If this is a new machine, run scripts/setup-local-db.ps1 to create the {Instance} LocalDB instance.")]
    private static partial void LogDatabaseUnavailable(ILogger logger, string instance, Exception ex);
}
