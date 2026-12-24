// Built by Junaid Malik · Simam Digital
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Data;
using Simam.Hire.Data.Procedures;
using Simam.Hire.Domain.Hires;
using Simam.Hire.Web.Features.Catalogue;

namespace Simam.Hire.Web.Features.Dashboard;

public sealed record MovementDue(int ContractId, string ContractNumber, string CustomerName, string ItemName, string? AssetTag, int Quantity, DateOnly Date, string SiteAddress);

public sealed record QuoteToPrice(int Id, string Number, string CustomerName, DateOnly HireStart, int Items, DateTimeOffset CreatedAt);

public sealed class OfficeDashboardViewModel
{
    public required BackOfficeKpis Kpis { get; init; }

    public required IReadOnlyList<MovementDue> GoingOut { get; init; }

    public required IReadOnlyList<MovementDue> DueBack { get; init; }

    public required IReadOnlyList<OverdueHire> Overdue { get; init; }

    public required IReadOnlyList<QuoteToPrice> QuotesToPrice { get; init; }

    public required string DepotName { get; init; }

    public required DateOnly Today { get; init; }
}

public sealed class UtilisationViewModel
{
    public required IReadOnlyList<UtilisationRow> Rows { get; init; }

    public required IReadOnlyList<DepotOption> Depots { get; init; }

    public int? DepotId { get; init; }

    public required DateOnly From { get; init; }

    public required DateOnly To { get; init; }

    public decimal OverallPercent => Rows.Sum(r => r.OwnedUnitDays) == 0 ? 0 : Math.Round(100m * Rows.Sum(r => r.OnHireUnitDays) / Rows.Sum(r => r.OwnedUnitDays), 1);

    public decimal TotalValue => Rows.Sum(r => r.HireValue);
}

public sealed class OfficeDashboardService(HireDbContext db, IHireProcedures procedures, CatalogueService catalogue, TimeProvider clock)
{
    private DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().Date);

    public async Task<OfficeDashboardViewModel> GetAsync(int? depotId, CancellationToken ct)
    {
        var today = Today;
        var lines = db.ContractLines.AsNoTracking().Where(l => depotId == null || l.Contract!.DepotId == depotId);

        var goingOut = await lines.Where(l => l.Status == ContractLineStatus.Reserved && l.Contract!.HireStart <= today)
            .OrderBy(l => l.Contract!.HireStart).ThenBy(l => l.Contract!.Number).Take(12)
            .Select(l => new MovementDue(l.ContractId, l.Contract!.Number, l.Contract.Customer!.Name, l.Model!.Name, null, l.Quantity, l.Contract.HireStart, l.Contract.SiteAddress))
            .ToListAsync(ct);
        var dueBack = await lines.Where(l => (l.Status == ContractLineStatus.OnHire && l.Contract!.ExpectedEnd == today) || l.Status == ContractLineStatus.OffHired)
            .OrderBy(l => l.Status).ThenBy(l => l.Contract!.Number).Take(12)
            .Select(l => new MovementDue(l.ContractId, l.Contract!.Number, l.Contract.Customer!.Name, l.Model!.Name, l.Asset!.AssetTag, l.Quantity,
                l.OffHireDate ?? l.Contract.ExpectedEnd, l.Contract.SiteAddress))
            .ToListAsync(ct);
        var quotes = await db.Quotes.AsNoTracking().Where(q => q.Status == QuoteStatus.Requested && (depotId == null || q.DepotId == depotId))
            .OrderBy(q => q.CreatedAt).Take(8)
            .Select(q => new QuoteToPrice(q.Id, q.Number, q.Customer!.Name, q.HireStart, q.Lines.Count, q.CreatedAt))
            .ToListAsync(ct);

        return new OfficeDashboardViewModel
        {
            Kpis = await procedures.GetBackOfficeKpisAsync(depotId, ct),
            Overdue = await procedures.GetOverdueHiresAsync(depotId, ct),
            GoingOut = goingOut,
            DueBack = dueBack,
            QuotesToPrice = quotes,
            DepotName = depotId is null ? "All depots" : await db.Depots.Where(d => d.Id == depotId).Select(d => d.Name).FirstAsync(ct),
            Today = today,
        };
    }

    public async Task<UtilisationViewModel> UtilisationAsync(DateOnly? from, DateOnly? to, int? depotId, CancellationToken ct)
    {
        var end = to ?? Today.AddDays(-1);
        var start = from ?? end.AddDays(-29);
        if (start > end)
        {
            (start, end) = (end, start);
        }

        return new UtilisationViewModel
        {
            Rows = await procedures.GetUtilisationAsync(start, end, depotId, ct),
            Depots = await catalogue.DepotsAsync(ct),
            DepotId = depotId,
            From = start,
            To = end,
        };
    }
}
