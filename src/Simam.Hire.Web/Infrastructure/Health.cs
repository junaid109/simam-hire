// Built by Junaid Malik · Simam Digital
using System.Text.Json;
using Dapper;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Simam.Hire.Data;
using Simam.Hire.Data.Procedures;
using Simam.Hire.Web.Infrastructure.Jobs;

namespace Simam.Hire.Web.Infrastructure;

/// <summary>The database answers, and no migrations are waiting.</summary>
internal sealed class DatabaseHealthCheck(HireDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var started = TimeProvider.System.GetTimestamp();
            if (!await db.Database.CanConnectAsync(cancellationToken))
            {
                return HealthCheckResult.Unhealthy("Cannot connect. Has scripts/setup-local-db.ps1 been run?");
            }

            var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
            var elapsed = TimeProvider.System.GetElapsedTime(started);
            var data = new Dictionary<string, object> { ["responseMs"] = (int)elapsed.TotalMilliseconds, ["pendingMigrations"] = pending.Count };
            return pending.Count == 0
                ? HealthCheckResult.Healthy($"Connected in {elapsed.TotalMilliseconds:N0} ms. Schema up to date.", data)
                : HealthCheckResult.Degraded($"{pending.Count} migration(s) waiting: {string.Join(", ", pending)}.", data: data);
        }
        catch (Exception ex) when (ex is Microsoft.Data.SqlClient.SqlException or InvalidOperationException)
        {
            return HealthCheckResult.Unhealthy("The database is not reachable.", ex);
        }
    }
}

/// <summary>Every stored procedure and function the app calls exists.</summary>
internal sealed class ProceduresHealthCheck(SqlConnectionFactory connections) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var expected = SqlScripts.All().Select(s => s.Name[(s.Name.IndexOf('_', StringComparison.Ordinal) + 1)..]).ToList();
        try
        {
            await using var connection = await connections.OpenAsync(cancellationToken);
            var present = (await connection.QueryAsync<string>(
                "SELECT o.name FROM sys.objects AS o WHERE o.schema_id = SCHEMA_ID(N'hire') AND o.type IN ('P', 'IF');")).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var missing = expected.Where(e => !present.Contains(e)).ToList();
            return missing.Count == 0
                ? HealthCheckResult.Healthy($"All {expected.Count} procedures and functions are installed.")
                : HealthCheckResult.Unhealthy($"Missing: {string.Join(", ", missing)}.");
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            return HealthCheckResult.Unhealthy("Could not read the catalogue views.", ex);
        }
    }
}

/// <summary>Each scheduled job ran in the last day, and its last run worked.</summary>
internal sealed class JobsHealthCheck(HireDbContext db, TimeProvider clock) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var since = clock.GetUtcNow().AddHours(-26);
            var latest = await db.JobRuns.AsNoTracking()
                .GroupBy(r => r.JobName)
                .Select(g => g.OrderByDescending(r => r.StartedAt).First())
                .ToListAsync(cancellationToken);
            var problems = JobCatalogue.Names
                .Select(name => (name, run: latest.FirstOrDefault(r => r.JobName == name)))
                .Where(x => x.run is null || x.run.StartedAt < since || !x.run.Succeeded)
                .Select(x => x.run is null ? $"{x.name} has never run" : !x.run.Succeeded ? $"{x.name} failed last time" : $"{x.name} has not run for over a day")
                .ToList();
            return problems.Count == 0
                ? HealthCheckResult.Healthy("Every job ran in the last day and succeeded.")
                : HealthCheckResult.Degraded(string.Join("; ", problems) + ".");
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            return HealthCheckResult.Unhealthy("Could not read job history.", ex);
        }
    }
}

internal static class HealthEndpoint
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static readonly HealthCheckOptions Options = new()
    {
        ResponseWriter = async (context, report) =>
        {
            context.Response.ContentType = "application/json";
            var body = new
            {
                status = report.Status.ToString(),
                totalMs = (int)report.TotalDuration.TotalMilliseconds,
                checks = report.Entries.Select(e => new
                {
                    name = e.Key,
                    status = e.Value.Status.ToString(),
                    description = e.Value.Description,
                    ms = (int)e.Value.Duration.TotalMilliseconds,
                }),
            };
            await context.Response.WriteAsync(JsonSerializer.Serialize(body, Json));
        },
    };
}
