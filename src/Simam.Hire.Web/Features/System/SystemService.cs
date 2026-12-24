// Built by Junaid Malik · Simam Digital
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Simam.Hire.Data;
using Simam.Hire.Domain.Hires;
using Simam.Hire.Domain.Operations;
using Simam.Hire.Web.Features.Catalogue;
using Simam.Hire.Web.Infrastructure;
using Simam.Hire.Web.Infrastructure.Jobs;

namespace Simam.Hire.Web.Features.SystemAdmin;

public sealed record TimingSummary(string Procedure, int Calls, int Failures, int AverageMs, int P95Ms, int MaxMs, DateTimeOffset LastCall);

public sealed record JobSummary(string Name, string Description, TimeOnly RunsAt, JobRun? Last, int FailuresLast14Days);

public sealed class SystemDashboardViewModel
{
    public required HealthReport Health { get; init; }

    public required IReadOnlyList<JobSummary> Jobs { get; init; }

    public required IReadOnlyList<TimingSummary> Timings { get; init; }

    public required IReadOnlyList<AuditEntry> RecentAudit { get; init; }

    public required int ActiveUsers { get; init; }

    public required int StaffUsers { get; init; }

    public required int PortalUsers { get; init; }

    public required int SignInsToday { get; init; }

    public required long AuditEntries { get; init; }

    public required string DatabaseSize { get; init; }
}

public sealed class TimingsViewModel
{
    public required IReadOnlyList<TimingSummary> Rows { get; init; }

    public required int Hours { get; init; }

    public required IReadOnlyList<ProcedureTiming> Slowest { get; init; }
}

public sealed class UserEditModel
{
    [Required(ErrorMessage = "Enter the person's name.")]
    [StringLength(200)]
    [Display(Name = "Name")]
    public string? DisplayName { get; set; }

    [Required(ErrorMessage = "Enter an email address.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(200)]
    public string? Email { get; set; }

    [Required]
    public string Role { get; set; } = Roles.Counter;

    [Display(Name = "Depot")]
    public int? DepotId { get; set; }

    [Display(Name = "Customer account")]
    public int? CustomerId { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;
}

public sealed record UserListItem(int Id, string DisplayName, string Email, string Role, string? Depot, string? Customer, bool IsActive, DateTimeOffset? LastSignInAt);

public sealed class UserFormPage
{
    public required UserEditModel Form { get; init; }

    public required IReadOnlyList<DepotOption> Depots { get; init; }

    public required IReadOnlyList<Quotes.CustomerOption> Customers { get; init; }

    public int? UserId { get; init; }
}

public sealed class AuditViewModel
{
    public required Page<AuditEntry> Page { get; init; }

    public required IReadOnlyList<string> Actions { get; init; }

    public string? Query { get; init; }

    public string? Action { get; init; }
}

/// <summary>The system management dashboard: health, jobs, timings, users, audit and settings.</summary>
public sealed class SystemService(
    HireDbContext db,
    HealthCheckService health,
    IServiceProvider services,
    CatalogueService catalogue,
    AuditTrail audit,
    ICurrentUser user,
    TimeProvider clock)
{
    public async Task<SystemDashboardViewModel> DashboardAsync(CancellationToken ct)
    {
        var startOfDay = new DateTimeOffset(clock.GetLocalNow().Date, clock.GetLocalNow().Offset);
        var size = await db.Database.SqlQueryRaw<decimal>(
            "SELECT CAST(SUM(size) * 8.0 / 1024 AS decimal(12, 1)) AS [Value] FROM sys.database_files").SingleAsync(ct);
        return new SystemDashboardViewModel
        {
            Health = await health.CheckHealthAsync(ct),
            Jobs = await JobsAsync(ct),
            Timings = (await TimingsAsync(24, ct)).Rows.Take(6).ToList(),
            RecentAudit = await db.AuditLog.AsNoTracking().OrderByDescending(a => a.At).Take(8).ToListAsync(ct),
            ActiveUsers = await db.Users.CountAsync(u => u.IsActive, ct),
            StaffUsers = await db.Users.CountAsync(u => u.IsActive && u.Role != Roles.Customer, ct),
            PortalUsers = await db.Users.CountAsync(u => u.IsActive && u.Role == Roles.Customer, ct),
            SignInsToday = await db.Users.CountAsync(u => u.LastSignInAt >= startOfDay, ct),
            AuditEntries = await db.AuditLog.LongCountAsync(ct),
            DatabaseSize = $"{size:N1} MB",
        };
    }

    public async Task<HealthReport> HealthAsync(CancellationToken ct) => await health.CheckHealthAsync(ct);

    public async Task<IReadOnlyList<JobSummary>> JobsAsync(CancellationToken ct)
    {
        await using var scope = services.CreateAsyncScope();
        var jobs = scope.ServiceProvider.GetServices<IHireJob>().ToList();
        var since = clock.GetUtcNow().AddDays(-14);
        var latest = await db.JobRuns.AsNoTracking().GroupBy(r => r.JobName).Select(g => g.OrderByDescending(r => r.StartedAt).First()).ToListAsync(ct);
        var failures = await db.JobRuns.AsNoTracking().Where(r => !r.Succeeded && r.StartedAt >= since).GroupBy(r => r.JobName)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        return jobs.Select(j => new JobSummary(j.Name, j.Description, j.RunsAt, latest.FirstOrDefault(r => r.JobName == j.Name), failures.GetValueOrDefault(j.Name)))
            .OrderBy(j => j.RunsAt).ToList();
    }

    public async Task<IReadOnlyList<JobRun>> JobHistoryAsync(CancellationToken ct) =>
        await db.JobRuns.AsNoTracking().OrderByDescending(r => r.StartedAt).Take(60).ToListAsync(ct);

    public async Task<TimingsViewModel> TimingsAsync(int hours, CancellationToken ct)
    {
        hours = Math.Clamp(hours, 1, 24 * 30);
        var since = clock.GetUtcNow().AddHours(-hours);
        var rows = await db.ProcedureTimings.AsNoTracking().Where(t => t.At >= since)
            .Select(t => new { t.Procedure, t.DurationMs, t.Failed, t.At }).ToListAsync(ct);
        var summaries = rows.GroupBy(r => r.Procedure).Select(g =>
        {
            var sorted = g.Select(x => x.DurationMs).Order().ToList();
            var p95 = sorted[Math.Clamp((int)Math.Ceiling(sorted.Count * 0.95) - 1, 0, sorted.Count - 1)];
            return new TimingSummary(g.Key, g.Count(), g.Count(x => x.Failed), (int)Math.Round(g.Average(x => x.DurationMs)), p95, sorted[^1], g.Max(x => x.At));
        }).OrderByDescending(s => s.P95Ms).ToList();
        return new TimingsViewModel
        {
            Rows = summaries,
            Hours = hours,
            Slowest = await db.ProcedureTimings.AsNoTracking().Where(t => t.At >= since).OrderByDescending(t => t.DurationMs).Take(10).ToListAsync(ct),
        };
    }

    public async Task<IReadOnlyList<UserListItem>> UsersAsync(CancellationToken ct) =>
        await db.Users.AsNoTracking()
            .OrderBy(u => u.Role == Roles.Customer).ThenBy(u => u.DisplayName)
            .Select(u => new UserListItem(u.Id, u.DisplayName, u.Email, u.Role,
                db.Depots.Where(d => d.Id == u.DepotId).Select(d => d.Name).FirstOrDefault(),
                db.Customers.Where(c => c.Id == u.CustomerId).Select(c => c.Name).FirstOrDefault(),
                u.IsActive, u.LastSignInAt))
            .ToListAsync(ct);

    public async Task<UserFormPage> UserFormAsync(UserEditModel form, int? id, CancellationToken ct) => new()
    {
        Form = form,
        UserId = id,
        Depots = await catalogue.DepotsAsync(ct),
        Customers = await db.Customers.AsNoTracking().OrderBy(c => c.Name).Select(c => new Quotes.CustomerOption(c.Id, c.AccountNumber, c.Name, c.OnStop)).ToListAsync(ct),
    };

    public async Task<UserEditModel?> EditFormAsync(int id, CancellationToken ct) =>
        await db.Users.AsNoTracking().Where(u => u.Id == id).Select(u => new UserEditModel
        {
            DisplayName = u.DisplayName,
            Email = u.Email,
            Role = u.Role,
            DepotId = u.DepotId,
            CustomerId = u.CustomerId,
            IsActive = u.IsActive,
        }).FirstOrDefaultAsync(ct);

    public async Task<int> SaveUserAsync(int? id, UserEditModel form, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(form);
        if (!Roles.All.Contains(form.Role))
        {
            throw new HireRuleException("Choose a role from the list.");
        }

        if (form.Role == Roles.Customer && form.CustomerId is null)
        {
            throw new HireRuleException("A customer user must be linked to a customer account.");
        }

        if (form.Role != Roles.Customer && form.DepotId is null)
        {
            throw new HireRuleException("Staff must have a home depot.");
        }

        var email = form.Email!.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email && u.Id != id, ct))
        {
            throw new HireRuleException($"{email} is already in use by another user.");
        }

        AppUser entity;
        if (id is null)
        {
            entity = new AppUser { CreatedAt = clock.GetUtcNow() };
            db.Users.Add(entity);
        }
        else
        {
            entity = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw new HireRuleException("That user no longer exists.");
            if (entity.Id == user.UserId && (!form.IsActive || form.Role != Roles.Administrator))
            {
                throw new HireRuleException("You cannot remove your own administrator access. Ask another administrator.");
            }
        }

        var before = entity.Role;
        entity.DisplayName = form.DisplayName!.Trim();
        entity.Email = email;
        entity.Role = form.Role;
        entity.DepotId = form.Role == Roles.Customer ? null : form.DepotId;
        entity.CustomerId = form.Role == Roles.Customer ? form.CustomerId : null;
        entity.IsActive = form.IsActive;
        await db.SaveChangesAsync(ct);
        audit.Record(id is null ? "UserCreated" : "UserUpdated", "User", entity.Id,
            id is null ? $"{entity.DisplayName} added as {Roles.Describe(entity.Role)}."
            : $"{entity.DisplayName} updated: {Roles.Describe(before)} to {Roles.Describe(entity.Role)}, {(entity.IsActive ? "active" : "deactivated")}.");
        await db.SaveChangesAsync(ct);
        return entity.Id;
    }

    public async Task<AuditViewModel> AuditAsync(string? query, string? action, int page, CancellationToken ct)
    {
        const int size = 40;
        var q = db.AuditLog.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(action))
        {
            q = q.Where(a => a.Action == action);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(a => a.Summary.Contains(term) || a.Actor.Contains(term) || a.EntityId == term);
        }

        var total = await q.CountAsync(ct);
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)size)));
        var items = await q.OrderByDescending(a => a.At).ThenByDescending(a => a.Id).Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new AuditViewModel
        {
            Page = new Page<AuditEntry>(items, page, size, total),
            Actions = await db.AuditLog.Select(a => a.Action).Distinct().OrderBy(a => a).ToListAsync(ct),
            Query = query,
            Action = action,
        };
    }

    public async Task<IReadOnlyList<SystemSetting>> SettingsAsync(CancellationToken ct) =>
        await db.Settings.AsNoTracking().OrderBy(s => s.Key).ToListAsync(ct);

    public async Task UpdateSettingAsync(string key, string? value, CancellationToken ct)
    {
        var setting = await db.Settings.FirstOrDefaultAsync(s => s.Key == key, ct) ?? throw new HireRuleException("That setting does not exist.");
        var newValue = (value ?? "").Trim();
        Validate(key, newValue);
        if (setting.Value == newValue)
        {
            return;
        }

        audit.Record("SettingChanged", "Setting", key, $"{key} changed from {setting.Value} to {newValue}.");
        setting.Value = newValue;
        setting.UpdatedAt = clock.GetUtcNow();
        setting.UpdatedBy = user.Name;
        await db.SaveChangesAsync(ct);
    }

    private static void Validate(string key, string value)
    {
        var ok = key switch
        {
            SettingKeys.VatRatePercent => decimal.TryParse(value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var v) && v is >= 0 and <= 100,
            SettingKeys.PaymentTermsDays or SettingKeys.QuoteValidityDays or SettingKeys.TimingRetentionDays =>
                int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) && n is >= 1 and <= 365,
            SettingKeys.OverdueGraceDays => int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var g) && g is >= 0 and <= 30,
            SettingKeys.PortalRequestsEnabled => value is "true" or "false",
            _ => value.Length is > 0 and <= 400,
        };
        if (!ok)
        {
            throw new HireRuleException($"\"{value}\" is not a valid value for {key}.");
        }
    }
}
