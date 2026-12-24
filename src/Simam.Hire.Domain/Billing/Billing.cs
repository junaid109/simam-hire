// Built by Junaid Malik · Simam Digital
using Simam.Hire.Domain.Customers;

namespace Simam.Hire.Domain.Billing;

public enum InvoiceStatus
{
    Issued = 0,
    PartCredited = 1,
    Credited = 2,
    Paid = 3,
}

/// <summary>An invoice raised by an invoicing run (stored procedure <c>hire.usp_RunInvoicing</c>).</summary>
public class Invoice
{
    public int Id { get; set; }

    /// <summary>Paperwork number, for example <c>INV-208114</c>.</summary>
    public string Number { get; set; } = "";

    public int CustomerId { get; set; }

    public Customer? Customer { get; set; }

    public int ContractId { get; set; }

    public int? InvoiceRunId { get; set; }

    public DateOnly PeriodFrom { get; set; }

    public DateOnly PeriodTo { get; set; }

    public DateOnly IssuedOn { get; set; }

    public DateOnly DueOn { get; set; }

    public decimal Net { get; set; }

    public decimal Vat { get; set; }

    public decimal Gross { get; set; }

    public InvoiceStatus Status { get; set; }

    public List<InvoiceLine> Lines { get; } = [];

    public List<CreditNote> CreditNotes { get; } = [];
}

public class InvoiceLine
{
    public int Id { get; set; }

    public int InvoiceId { get; set; }

    public int? ContractLineId { get; set; }

    public int? DamageChargeId { get; set; }

    public string Description { get; set; } = "";

    public int Quantity { get; set; }

    public int ChargeableDays { get; set; }

    public decimal Net { get; set; }
}

/// <summary>A credit against an issued invoice. Issued through <c>hire.usp_IssueCreditNote</c>.</summary>
public class CreditNote
{
    public int Id { get; set; }

    /// <summary>Paperwork number, for example <c>CN-000318</c>.</summary>
    public string Number { get; set; } = "";

    public int InvoiceId { get; set; }

    public Invoice? Invoice { get; set; }

    public string Reason { get; set; } = "";

    public decimal Net { get; set; }

    public decimal Vat { get; set; }

    public decimal Gross { get; set; }

    public DateTimeOffset IssuedAt { get; set; }

    public string IssuedBy { get; set; } = "";
}

public enum RunStatus
{
    Running = 0,
    Completed = 1,
    Failed = 2,
}

/// <summary>One execution of the invoicing run.</summary>
public class InvoiceRun
{
    public int Id { get; set; }

    /// <summary>Everything on hire is charged up to and including this date.</summary>
    public DateOnly PeriodTo { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }

    public string StartedBy { get; set; } = "";

    public RunStatus Status { get; set; }

    public int InvoicesCreated { get; set; }

    public decimal TotalNet { get; set; }

    public string? Message { get; set; }
}
