// Built by Junaid Malik · Simam Digital
namespace Simam.Hire.Data.Procedures;

/// <summary>Typed calls to the Simam Hire stored procedures. One method per procedure.</summary>
public interface IHireProcedures
{
    Task<IReadOnlyList<AvailabilityRow>> GetAvailabilityAsync(AvailabilityQuery query, CancellationToken cancellationToken);

    Task<IReadOnlyList<CalendarCell>> GetAvailabilityCalendarAsync(int depotId, DateOnly from, int days, int? categoryId, CancellationToken cancellationToken);

    Task<IReadOnlyList<UtilisationRow>> GetUtilisationAsync(DateOnly from, DateOnly to, int? depotId, CancellationToken cancellationToken);

    Task<InvoiceRunResult> RunInvoicingAsync(DateOnly periodTo, string runBy, decimal vatRatePercent, int paymentTermsDays, CancellationToken cancellationToken);

    Task<CreditNoteResult> IssueCreditNoteAsync(int invoiceId, decimal net, string reason, string issuedBy, CancellationToken cancellationToken);

    Task<BackOfficeKpis> GetBackOfficeKpisAsync(int? depotId, CancellationToken cancellationToken);

    Task<IReadOnlyList<OverdueHire>> GetOverdueHiresAsync(int? depotId, CancellationToken cancellationToken);
}

public sealed record AvailabilityQuery(DateOnly From, DateOnly To, int? ModelId = null, int? CategoryId = null, int? DepotId = null);

public sealed class HireProcedures(ProcedureGateway gateway, TimeProvider clock) : IHireProcedures
{
    private DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().Date);

    public Task<IReadOnlyList<AvailabilityRow>> GetAvailabilityAsync(AvailabilityQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return gateway.QueryAsync<AvailabilityRow>("hire.usp_GetAvailability", new
        {
            query.From,
            query.To,
            Today,
            query.ModelId,
            query.CategoryId,
            query.DepotId,
        }, cancellationToken);
    }

    public Task<IReadOnlyList<CalendarCell>> GetAvailabilityCalendarAsync(int depotId, DateOnly from, int days, int? categoryId, CancellationToken cancellationToken) =>
        gateway.QueryAsync<CalendarCell>("hire.usp_GetAvailabilityCalendar", new { DepotId = depotId, From = from, Days = days, Today, CategoryId = categoryId }, cancellationToken);

    public Task<IReadOnlyList<UtilisationRow>> GetUtilisationAsync(DateOnly from, DateOnly to, int? depotId, CancellationToken cancellationToken) =>
        gateway.QueryAsync<UtilisationRow>("hire.usp_GetUtilisation", new { From = from, To = to, Today, DepotId = depotId }, cancellationToken);

    public Task<InvoiceRunResult> RunInvoicingAsync(DateOnly periodTo, string runBy, decimal vatRatePercent, int paymentTermsDays, CancellationToken cancellationToken) =>
        gateway.QuerySingleAsync<InvoiceRunResult>("hire.usp_RunInvoicing", new
        {
            PeriodTo = periodTo,
            Today,
            RunBy = runBy,
            VatRatePercent = vatRatePercent,
            PaymentTermsDays = paymentTermsDays,
        }, cancellationToken);

    public Task<CreditNoteResult> IssueCreditNoteAsync(int invoiceId, decimal net, string reason, string issuedBy, CancellationToken cancellationToken) =>
        gateway.QuerySingleAsync<CreditNoteResult>("hire.usp_IssueCreditNote", new { InvoiceId = invoiceId, Net = net, Reason = reason, IssuedBy = issuedBy }, cancellationToken);

    public Task<BackOfficeKpis> GetBackOfficeKpisAsync(int? depotId, CancellationToken cancellationToken) =>
        gateway.QuerySingleAsync<BackOfficeKpis>("hire.usp_GetBackOfficeKpis", new { Today, DepotId = depotId }, cancellationToken);

    public Task<IReadOnlyList<OverdueHire>> GetOverdueHiresAsync(int? depotId, CancellationToken cancellationToken) =>
        gateway.QueryAsync<OverdueHire>("hire.usp_GetOverdueHires", new { Today, DepotId = depotId }, cancellationToken);
}

public sealed class AvailabilityRow
{
    public int ModelId { get; set; }

    public string ModelCode { get; set; } = "";

    public string ModelName { get; set; } = "";

    public int DepotId { get; set; }

    public string DepotCode { get; set; } = "";

    public string DepotName { get; set; } = "";

    public int Fleet { get; set; }

    public int OutOfService { get; set; }

    public int PeakCommitted { get; set; }

    public int Available { get; set; }

    public int AvailableAfterProvisional { get; set; }
}

public sealed class CalendarCell
{
    public int ModelId { get; set; }

    public string ModelCode { get; set; } = "";

    public string ModelName { get; set; } = "";

    public string CategoryName { get; set; } = "";

    public DateOnly Day { get; set; }

    public int Fleet { get; set; }

    public int OutOfService { get; set; }

    public int Committed { get; set; }

    public int Provisional { get; set; }

    public int Available { get; set; }
}

public sealed class UtilisationRow
{
    public int CategoryId { get; set; }

    public string CategoryName { get; set; } = "";

    public int Fleet { get; set; }

    public int OwnedUnitDays { get; set; }

    public int OnHireUnitDays { get; set; }

    public decimal? UtilisationPercent { get; set; }

    public decimal HireValue { get; set; }
}

public sealed class InvoiceRunResult
{
    public int RunId { get; set; }

    public int InvoicesCreated { get; set; }

    public decimal TotalNet { get; set; }

    public decimal TotalVat { get; set; }
}

public sealed class CreditNoteResult
{
    public int CreditNoteId { get; set; }

    public string Number { get; set; } = "";

    public decimal Net { get; set; }

    public decimal Vat { get; set; }

    public decimal Gross { get; set; }
}

public sealed class BackOfficeKpis
{
    public int ItemsOnHire { get; set; }

    public int GoingOutToday { get; set; }

    public int LateGoingOut { get; set; }

    public int DueBackToday { get; set; }

    public int OverdueReturns { get; set; }

    public int AwaitingCollection { get; set; }

    public int QuotesToPrice { get; set; }

    public int QuotesWithCustomer { get; set; }

    public int CustomersOnStop { get; set; }

    public int FleetUnits { get; set; }

    public int FleetOnHire { get; set; }

    public decimal UtilisationPercent { get; set; }

    public int InspectionsOverdue { get; set; }

    public int InWorkshop { get; set; }

    public decimal AccruedNotInvoiced { get; set; }

    public decimal DamageToInvoice { get; set; }
}

public sealed class OverdueHire
{
    public int ContractLineId { get; set; }

    public int ContractId { get; set; }

    public string ContractNumber { get; set; } = "";

    public int CustomerId { get; set; }

    public string CustomerName { get; set; } = "";

    public string CustomerPhone { get; set; } = "";

    public string ModelName { get; set; } = "";

    public string? AssetTag { get; set; }

    public DateOnly ExpectedEnd { get; set; }

    public int DaysOverdue { get; set; }

    public string DepotCode { get; set; } = "";
}
