// Built by Junaid Malik · Simam Digital
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Data;
using Simam.Hire.Data.Procedures;
using Simam.Hire.Domain.Catalogue;
using Simam.Hire.Domain.Hires;
using Simam.Hire.Domain.Operations;

namespace Simam.Hire.Web.Infrastructure.Jobs;

/// <summary>What a job did, in words for the system dashboard.</summary>
public sealed record JobOutcome(int ItemsAffected, string Message);

/// <summary>A nightly housekeeping job.</summary>
public interface IHireJob
{
    string Name { get; }

    string Description { get; }

    /// <summary>Local time of day the scheduler runs it.</summary>
    TimeOnly RunsAt { get; }

    Task<JobOutcome> RunAsync(CancellationToken cancellationToken);
}

public static class JobCatalogue
{
    public const string QuoteExpiry = "Quote expiry";
    public const string OverdueHireCheck = "Overdue hire check";
    public const string InspectionDueList = "Inspection due list";
    public const string TimingRetention = "Timing retention";

    public static readonly IReadOnlyList<string> Names = [QuoteExpiry, OverdueHireCheck, InspectionDueList, TimingRetention];
}

/// <summary>Sent quotes past their valid-until date become Expired, so they stop holding provisional stock.</summary>
internal sealed class QuoteExpiryJob(HireDbContext db, TimeProvider clock) : IHireJob
{
    public string Name => JobCatalogue.QuoteExpiry;

    public string Description => "Marks sent and accepted quotes past their valid-until date as expired.";

    public TimeOnly RunsAt => new(1, 30);

    public async Task<JobOutcome> RunAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.GetLocalNow().Date);
        var count = await db.Quotes
            .Where(q => (q.Status == QuoteStatus.Sent || q.Status == QuoteStatus.Accepted) && q.ValidUntil < today && q.HireStart < today)
            .ExecuteUpdateAsync(s => s.SetProperty(q => q.Status, QuoteStatus.Expired), cancellationToken);
        return new JobOutcome(count, count == 0 ? "No quotes to expire." : $"{count} quote(s) expired.");
    }
}

/// <summary>Builds the morning chase list of items not back on time.</summary>
internal sealed class OverdueHireCheckJob(IHireProcedures procedures) : IHireJob
{
    public string Name => JobCatalogue.OverdueHireCheck;

    public string Description => "Lists items still out after their expected return date (hire.usp_GetOverdueHires).";

    public TimeOnly RunsAt => new(6, 0);

    public async Task<JobOutcome> RunAsync(CancellationToken cancellationToken)
    {
        var overdue = await procedures.GetOverdueHiresAsync(null, cancellationToken);
        var worst = overdue.Count == 0 ? "" : $" Longest: {overdue.Max(o => o.DaysOverdue)} days.";
        return new JobOutcome(overdue.Count, $"{overdue.Count} item(s) overdue.{worst}");
    }
}

/// <summary>Counts machines whose statutory inspection falls due in the next fortnight.</summary>
internal sealed class InspectionDueJob(HireDbContext db, TimeProvider clock) : IHireJob
{
    public string Name => JobCatalogue.InspectionDueList;

    public string Description => "Finds assets whose LOLER or service inspection is due in the next 14 days.";

    public TimeOnly RunsAt => new(6, 5);

    public async Task<JobOutcome> RunAsync(CancellationToken cancellationToken)
    {
        var horizon = DateOnly.FromDateTime(clock.GetLocalNow().Date).AddDays(14);
        var due = await db.Assets.CountAsync(a => a.Status != AssetStatus.Retired && a.NextInspectionDue <= horizon, cancellationToken);
        return new JobOutcome(due, $"{due} asset(s) due inspection by {horizon:d MMM}.");
    }
}

/// <summary>Keeps the stored-procedure timing table to the retention window.</summary>
internal sealed class TimingRetentionJob(HireDbContext db, SettingsStore settings, TimeProvider clock) : IHireJob
{
    public string Name => JobCatalogue.TimingRetention;

    public string Description => "Deletes stored-procedure timings older than the retention setting.";

    public TimeOnly RunsAt => new(2, 0);

    public async Task<JobOutcome> RunAsync(CancellationToken cancellationToken)
    {
        var days = await settings.GetIntAsync(SettingKeys.TimingRetentionDays, 30, cancellationToken);
        var cutoff = clock.GetUtcNow().AddDays(-days);
        var deleted = await db.ProcedureTimings.Where(t => t.At < cutoff).ExecuteDeleteAsync(cancellationToken);
        return new JobOutcome(deleted, $"{deleted} timing row(s) older than {days} days removed.");
    }
}

/// <summary>Runs a job by name and records the run in <c>ops.JobRuns</c>, success or failure.</summary>
public sealed partial class JobRunner(IServiceScopeFactory scopes, TimeProvider clock, ILogger<JobRunner> logger)
{
    public async Task<JobRun> RunAsync(string name, string triggeredBy, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var job = scope.ServiceProvider.GetServices<IHireJob>().SingleOrDefault(j => j.Name == name)
            ?? throw new HireRuleException($"There is no job called \"{name}\".");
        var db = scope.ServiceProvider.GetRequiredService<HireDbContext>();

        var run = new JobRun { JobName = name, StartedAt = clock.GetUtcNow(), TriggeredBy = triggeredBy };
        try
        {
            var outcome = await job.RunAsync(cancellationToken);
            run.Succeeded = true;
            run.ItemsAffected = outcome.ItemsAffected;
            run.Message = outcome.Message;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogJobFailed(logger, name, ex);
            run.Succeeded = false;
            run.Message = ex.Message.Length > 1000 ? ex.Message[..1000] : ex.Message;
        }

        run.FinishedAt = clock.GetUtcNow();
        db.JobRuns.Add(run);
        await db.SaveChangesAsync(cancellationToken);
        return run;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Job {Job} failed")]
    private static partial void LogJobFailed(ILogger logger, string job, Exception ex);
}

/// <summary>
/// Runs each job once a day after its time. Checks every minute; a job that missed its slot (the app was stopped)
/// runs at the next check. Turned off in tests with <c>Jobs:Enabled=false</c>.
/// </summary>
internal sealed partial class JobScheduler(IServiceScopeFactory scopes, JobRunner runner, TimeProvider clock, ILogger<JobScheduler> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), clock);
        do
        {
            try
            {
                await RunDueJobsAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogSchedulerFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunDueJobsAsync(CancellationToken ct)
    {
        var now = clock.GetLocalNow();
        var startOfDay = new DateTimeOffset(now.Date, now.Offset);
        List<(string Name, TimeOnly At)> jobs;
        Dictionary<string, DateTimeOffset> lastRuns;
        await using (var scope = scopes.CreateAsyncScope())
        {
            jobs = scope.ServiceProvider.GetServices<IHireJob>().Select(j => (j.Name, j.RunsAt)).ToList();
            var db = scope.ServiceProvider.GetRequiredService<HireDbContext>();
            lastRuns = await db.JobRuns.AsNoTracking()
                .Where(r => r.TriggeredBy == "Schedule")
                .GroupBy(r => r.JobName)
                .Select(g => new { g.Key, Last = g.Max(r => r.StartedAt) })
                .ToDictionaryAsync(x => x.Key, x => x.Last, ct);
        }

        foreach (var (name, at) in jobs)
        {
            var due = startOfDay.Add(at.ToTimeSpan());
            var ranToday = lastRuns.TryGetValue(name, out var last) && last >= due;
            if (now >= due && !ranToday)
            {
                await runner.RunAsync(name, "Schedule", ct);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Job scheduler pass failed")]
    private static partial void LogSchedulerFailed(ILogger logger, Exception ex);
}
