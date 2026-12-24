// Built by Junaid Malik · Simam Digital
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Data;
using Simam.Hire.Data.Procedures;
using Simam.Hire.Domain.Catalogue;
using Simam.Hire.Domain.Hires;
using Simam.Hire.Web.Features.Catalogue;
using Simam.Hire.Web.Infrastructure;

namespace Simam.Hire.Web.Features.Stock;

public sealed record StockRow(int ModelId, string Code, string Name, string Category, bool IsSerialised, int Total, int Available, int OnHire, int InWorkshop, int Quarantined, int InspectionDue);

public sealed class StockViewModel
{
    public required IReadOnlyList<StockRow> Rows { get; init; }

    public required IReadOnlyList<DepotOption> Depots { get; init; }

    public required IReadOnlyList<CategoryCard> Categories { get; init; }

    public int? DepotId { get; init; }

    public int? CategoryId { get; init; }
}

public sealed record AssetListItem(int Id, string AssetTag, string SerialNumber, string ModelName, string DepotCode, AssetStatus Status, int? HoursMeter, DateOnly? NextInspectionDue, bool InspectionOverdue, string? OnContract, int? ContractId);

public sealed class AssetListViewModel
{
    public required IReadOnlyList<AssetListItem> Assets { get; init; }

    public required IReadOnlyList<DepotOption> Depots { get; init; }

    public int? DepotId { get; init; }

    public int? ModelId { get; init; }

    public string? ModelName { get; init; }

    public AssetStatus? Status { get; init; }

    public string? Query { get; init; }
}

public sealed record AssetHistoryItem(DateTimeOffset At, string ContractNumber, int ContractId, string CustomerName, MovementType Type, ConditionGrade Condition, int? HoursMeter, bool FuelFull, string? Notes, string RecordedBy);

public sealed class AssetDetailsViewModel
{
    public required Asset Asset { get; init; }

    public required IReadOnlyList<AssetHistoryItem> History { get; init; }

    public required DateOnly Today { get; init; }

    public int DaysOnHireLast90 { get; init; }
}

public sealed class CalendarViewModel
{
    public required IReadOnlyList<DepotOption> Depots { get; init; }

    public required IReadOnlyList<CategoryCard> Categories { get; init; }

    public required int DepotId { get; init; }

    public int? CategoryId { get; init; }

    public required DateOnly From { get; init; }

    public required int Days { get; init; }

    public required IReadOnlyList<IGrouping<(int ModelId, string Code, string Name, string Category), CalendarCell>> Rows { get; init; }

    public required DateOnly Today { get; init; }
}

public sealed class StockService(HireDbContext db, IHireProcedures procedures, CatalogueService catalogue, AuditTrail audit, TimeProvider clock)
{
    private DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().Date);

    public async Task<StockViewModel> IndexAsync(int? depotId, int? categoryId, CancellationToken ct)
    {
        var today = Today;
        var models = db.Models.AsNoTracking().Where(m => m.IsActive && (categoryId == null || m.CategoryId == categoryId));
        var rows = await models
            .OrderBy(m => m.Category!.SortOrder).ThenBy(m => m.Code)
            .Select(m => new
            {
                m.Id,
                m.Code,
                m.Name,
                Category = m.Category!.Name,
                m.IsSerialised,
                Assets = m.Assets.Where(a => a.Status != AssetStatus.Retired && (depotId == null || a.DepotId == depotId))
                    .Select(a => new { a.Status, a.NextInspectionDue }).ToList(),
                Bulk = db.BulkStock.Where(b => b.ModelId == m.Id && (depotId == null || b.DepotId == depotId)).Sum(b => (int?)b.Quantity) ?? 0,
                BulkOut = db.ContractLines.Where(l => l.ModelId == m.Id && (l.Status == ContractLineStatus.OnHire || l.Status == ContractLineStatus.OffHired)
                    && (depotId == null || l.Contract!.DepotId == depotId)).Sum(l => (int?)l.Quantity) ?? 0,
            })
            .ToListAsync(ct);

        return new StockViewModel
        {
            Depots = await catalogue.DepotsAsync(ct),
            Categories = await catalogue.CategoriesAsync(ct),
            DepotId = depotId,
            CategoryId = categoryId,
            Rows = rows.Select(r => r.IsSerialised
                ? new StockRow(r.Id, r.Code, r.Name, r.Category, true, r.Assets.Count,
                    r.Assets.Count(a => a.Status == AssetStatus.Available),
                    r.Assets.Count(a => a.Status == AssetStatus.OnHire),
                    r.Assets.Count(a => a.Status == AssetStatus.InWorkshop),
                    r.Assets.Count(a => a.Status == AssetStatus.Quarantined),
                    r.Assets.Count(a => a.Status == AssetStatus.Available && a.NextInspectionDue < today))
                : new StockRow(r.Id, r.Code, r.Name, r.Category, false, r.Bulk, Math.Max(0, r.Bulk - r.BulkOut), r.BulkOut, 0, 0, 0))
                .Where(r => r.Total > 0)
                .ToList(),
        };
    }

    public async Task<AssetListViewModel> AssetsAsync(int? depotId, int? modelId, AssetStatus? status, string? query, CancellationToken ct)
    {
        var today = Today;
        var q = db.Assets.AsNoTracking().Where(a => (depotId == null || a.DepotId == depotId) && (modelId == null || a.ModelId == modelId));
        q = status is null ? q.Where(a => a.Status != AssetStatus.Retired) : q.Where(a => a.Status == status);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(a => a.AssetTag.Contains(term) || a.SerialNumber.Contains(term) || a.Model!.Name.Contains(term));
        }

        var assets = await q.OrderBy(a => a.AssetTag).Take(400)
            .Select(a => new AssetListItem(a.Id, a.AssetTag, a.SerialNumber, a.Model!.Name, a.Depot!.Code, a.Status, a.HoursMeter, a.NextInspectionDue,
                a.NextInspectionDue < today,
                db.ContractLines.Where(l => l.AssetId == a.Id && (l.Status == ContractLineStatus.OnHire || l.Status == ContractLineStatus.OffHired)).Select(l => l.Contract!.Number).FirstOrDefault(),
                db.ContractLines.Where(l => l.AssetId == a.Id && (l.Status == ContractLineStatus.OnHire || l.Status == ContractLineStatus.OffHired)).Select(l => (int?)l.ContractId).FirstOrDefault()))
            .ToListAsync(ct);

        return new AssetListViewModel
        {
            Assets = assets,
            Depots = await catalogue.DepotsAsync(ct),
            DepotId = depotId,
            ModelId = modelId,
            ModelName = modelId is null ? null : await db.Models.Where(m => m.Id == modelId).Select(m => m.Name).FirstOrDefaultAsync(ct),
            Status = status,
            Query = query,
        };
    }

    public async Task<AssetDetailsViewModel?> AssetAsync(int id, CancellationToken ct)
    {
        var asset = await db.Assets.AsNoTracking().Include(a => a.Model).ThenInclude(m => m!.Category).Include(a => a.Depot).FirstOrDefaultAsync(a => a.Id == id, ct);
        if (asset is null)
        {
            return null;
        }

        var history = await db.AssetMovements.AsNoTracking()
            .Join(db.ContractLines.Where(l => l.AssetId == id), m => m.ContractLineId, l => l.Id, (m, l) => new { m, l })
            .OrderByDescending(x => x.m.At)
            .Take(60)
            .Select(x => new AssetHistoryItem(x.m.At, x.l.Contract!.Number, x.l.ContractId, x.l.Contract.Customer!.Name, x.m.Type, x.m.Condition, x.m.HoursMeter, x.m.FuelFull, x.m.Notes, x.m.RecordedBy))
            .ToListAsync(ct);

        var today = Today;
        var since = today.AddDays(-89);
        var periods = await db.ContractLines.AsNoTracking()
            .Where(l => l.AssetId == id && l.OnHireDate != null && l.OnHireDate <= today)
            .Select(l => new { Start = l.OnHireDate!.Value, End = l.ReturnedOn ?? l.OffHireDate ?? today })
            .ToListAsync(ct);
        var days = periods.Sum(p => Math.Max(0, (p.End < today ? p.End : today).DayNumber - (p.Start > since ? p.Start : since).DayNumber + 1));

        return new AssetDetailsViewModel { Asset = asset, History = history, Today = today, DaysOnHireLast90 = Math.Min(90, days) };
    }

    public async Task SetStatusAsync(int id, AssetStatus status, CancellationToken ct)
    {
        var asset = await db.Assets.Include(a => a.Model).FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw new HireRuleException("That asset no longer exists.");
        if (asset.Status == AssetStatus.OnHire || status == AssetStatus.OnHire)
        {
            throw new HireRuleException("Machines go on and off hire through their contract, not here.");
        }

        var before = asset.Status;
        asset.Status = status;
        audit.Record("AssetStatusChanged", "Asset", asset.Id, $"{asset.AssetTag} {Words.Of(before)} to {Words.Of(status)}.");
        await db.SaveChangesAsync(ct);
    }

    public async Task RecordInspectionAsync(int id, CancellationToken ct)
    {
        var asset = await db.Assets.Include(a => a.Model).ThenInclude(m => m!.Category).FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new HireRuleException("That asset no longer exists.");
        var lifting = asset.Model!.Category!.Slug is "access-platforms" or "lifting-handling";
        asset.LastInspection = Today;
        asset.NextInspectionDue = Today.AddMonths(lifting ? 6 : 12);
        audit.Record("InspectionRecorded", "Asset", asset.Id, $"{asset.AssetTag} inspected; next due {asset.NextInspectionDue:dd/MM/yyyy}.");
        await db.SaveChangesAsync(ct);
    }

    public async Task<CalendarViewModel> CalendarAsync(int? depotId, int? categoryId, DateOnly? from, int days, CancellationToken ct)
    {
        var depots = await catalogue.DepotsAsync(ct);
        var depot = depotId ?? depots[0].Id;
        var start = from ?? Today;
        days = Math.Clamp(days, 7, 42);
        var cells = await procedures.GetAvailabilityCalendarAsync(depot, start, days, categoryId, ct);
        return new CalendarViewModel
        {
            Depots = depots,
            Categories = await catalogue.CategoriesAsync(ct),
            DepotId = depot,
            CategoryId = categoryId,
            From = start,
            Days = days,
            Today = Today,
            Rows = cells.GroupBy(c => (c.ModelId, c.ModelCode, c.ModelName, c.CategoryName)).ToList(),
        };
    }
}
