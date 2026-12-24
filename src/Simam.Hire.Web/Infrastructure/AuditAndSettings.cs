// Built by Junaid Malik · Simam Digital
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Data;
using Simam.Hire.Domain.Operations;

namespace Simam.Hire.Web.Infrastructure;

/// <summary>
/// Adds audit entries to the current unit of work, so an entry is saved in the same transaction as the change it
/// describes, or not at all.
/// </summary>
public sealed class AuditTrail(HireDbContext db, ICurrentUser user, TimeProvider clock)
{
    public void Record(string action, string entityType, object entityId, string summary) =>
        db.AuditLog.Add(new AuditEntry
        {
            At = clock.GetUtcNow(),
            Actor = user.Name,
            Action = action,
            EntityType = entityType,
            EntityId = Convert.ToString(entityId, CultureInfo.InvariantCulture) ?? "",
            Summary = summary.Length > 1000 ? summary[..1000] : summary,
        });
}

/// <summary>Reads the administrator's settings, once per request.</summary>
public sealed class SettingsStore(HireDbContext db)
{
    private Dictionary<string, string>? cache;

    public async Task<string> GetAsync(string key, string fallback, CancellationToken ct)
    {
        cache ??= await db.Settings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, ct);
        return cache.TryGetValue(key, out var value) ? value : fallback;
    }

    public async Task<int> GetIntAsync(string key, int fallback, CancellationToken ct) =>
        int.TryParse(await GetAsync(key, "", ct), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    public async Task<decimal> GetDecimalAsync(string key, decimal fallback, CancellationToken ct) =>
        decimal.TryParse(await GetAsync(key, "", ct), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    public async Task<bool> GetBoolAsync(string key, bool fallback, CancellationToken ct) =>
        bool.TryParse(await GetAsync(key, "", ct), out var v) ? v : fallback;
}

/// <summary>Well-known setting keys.</summary>
public static class SettingKeys
{
    public const string CompanyName = "Company.Name";
    public const string VatRatePercent = "Billing.VatRatePercent";
    public const string PaymentTermsDays = "Billing.PaymentTermsDays";
    public const string QuoteValidityDays = "Quotes.ValidityDays";
    public const string PortalRequestsEnabled = "Portal.RequestsEnabled";
    public const string TimingRetentionDays = "Jobs.TimingRetentionDays";
    public const string OverdueGraceDays = "Jobs.OverdueGraceDays";
}
