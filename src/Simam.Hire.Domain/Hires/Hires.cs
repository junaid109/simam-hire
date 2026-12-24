// Built by Junaid Malik · Simam Digital
using Simam.Hire.Domain.Catalogue;
using Simam.Hire.Domain.Customers;

namespace Simam.Hire.Domain.Hires;

public enum QuoteStatus
{
    /// <summary>Raised by a customer on the portal; the counter has not priced it yet.</summary>
    Requested = 0,
    Draft = 1,
    Sent = 2,
    Accepted = 3,
    Declined = 4,
    Expired = 5,

    /// <summary>Turned into a hire contract. Terminal.</summary>
    Converted = 6,
}

public enum QuoteSource
{
    Counter = 0,
    Portal = 1,
    Phone = 2,
}

/// <summary>A priced offer to hire equipment for a period. Accepted quotes become a <see cref="Contract"/>.</summary>
public class Quote
{
    public int Id { get; set; }

    /// <summary>Paperwork number, for example <c>Q-004127</c>.</summary>
    public string Number { get; set; } = "";

    public int CustomerId { get; set; }

    public Customer? Customer { get; set; }

    public int DepotId { get; set; }

    public Depot? Depot { get; set; }

    public QuoteStatus Status { get; set; }

    public QuoteSource Source { get; set; }

    public DateOnly HireStart { get; set; }

    public DateOnly HireEnd { get; set; }

    public DateOnly ValidUntil { get; set; }

    public string? SiteAddress { get; set; }

    public string? CustomerReference { get; set; }

    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "";

    public int? ContractId { get; set; }

    public List<QuoteLine> Lines { get; } = [];

    public decimal NetTotal => Lines.Sum(l => l.LineTotal);
}

public class QuoteLine
{
    public int Id { get; set; }

    public int QuoteId { get; set; }

    public int ModelId { get; set; }

    public EquipmentModel? Model { get; set; }

    public int Quantity { get; set; } = 1;

    public decimal DayRate { get; set; }

    public decimal WeekRate { get; set; }

    /// <summary>Hire charge for the quote period, stored when the quote is priced.</summary>
    public decimal LineTotal { get; set; }
}

public enum ContractStatus
{
    /// <summary>Booked; nothing has left the depot yet.</summary>
    Open = 0,
    OnHire = 1,

    /// <summary>Some lines are back, some still out.</summary>
    PartReturned = 2,

    /// <summary>Every line is back and the final invoice has run.</summary>
    Closed = 3,
    Cancelled = 4,
}

/// <summary>A hire contract: what the customer has, where it is and from when it is chargeable.</summary>
public class Contract
{
    public int Id { get; set; }

    /// <summary>Paperwork number, for example <c>HC-010233</c>.</summary>
    public string Number { get; set; } = "";

    public int CustomerId { get; set; }

    public Customer? Customer { get; set; }

    public int DepotId { get; set; }

    public Depot? Depot { get; set; }

    public int? QuoteId { get; set; }

    public ContractStatus Status { get; set; }

    public DateOnly HireStart { get; set; }

    public DateOnly ExpectedEnd { get; set; }

    public string SiteAddress { get; set; } = "";

    public string? PurchaseOrder { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "";

    public List<ContractLine> Lines { get; } = [];
}

public enum ContractLineStatus
{
    Reserved = 0,
    OnHire = 1,

    /// <summary>The customer has called it off; charging has stopped and it is waiting to be collected.</summary>
    OffHired = 2,
    Returned = 3,
    Cancelled = 4,
}

/// <summary>One item (or a quantity of a bulk item) on a contract.</summary>
public class ContractLine
{
    public int Id { get; set; }

    public int ContractId { get; set; }

    public Contract? Contract { get; set; }

    public int ModelId { get; set; }

    public EquipmentModel? Model { get; set; }

    /// <summary>The serialised unit sent out. Null while reserved, and always null for bulk models.</summary>
    public int? AssetId { get; set; }

    public Asset? Asset { get; set; }

    public int Quantity { get; set; } = 1;

    public decimal DayRate { get; set; }

    public decimal WeekRate { get; set; }

    public ContractLineStatus Status { get; set; }

    /// <summary>First chargeable day: the check-out date.</summary>
    public DateOnly? OnHireDate { get; set; }

    /// <summary>Last chargeable day, set when the customer calls the item off.</summary>
    public DateOnly? OffHireDate { get; set; }

    public DateOnly? ReturnedOn { get; set; }

    /// <summary>Charged up to and including this date by earlier invoice runs.</summary>
    public DateOnly? InvoicedThrough { get; set; }

    /// <summary>Every chargeable day, up to the off-hire date, has been invoiced. Set by the invoicing run.</summary>
    public bool FullyInvoiced { get; set; }

    public List<AssetMovement> Movements { get; } = [];

    public List<DamageCharge> DamageCharges { get; } = [];
}

public enum MovementType
{
    CheckOut = 0,
    CheckIn = 1,
}

/// <summary>Condition grades used on check-out and check-in sheets.</summary>
public enum ConditionGrade
{
    /// <summary>As new.</summary>
    A = 0,

    /// <summary>Normal wear.</summary>
    B = 1,

    /// <summary>Damaged but working.</summary>
    C = 2,

    /// <summary>Not fit for hire.</summary>
    D = 3,
}

/// <summary>A check-out or check-in, with the condition notes taken at the counter or the yard.</summary>
public class AssetMovement
{
    public int Id { get; set; }

    public int ContractLineId { get; set; }

    public MovementType Type { get; set; }

    public DateTimeOffset At { get; set; }

    public string RecordedBy { get; set; } = "";

    public ConditionGrade Condition { get; set; }

    public int? HoursMeter { get; set; }

    public bool FuelFull { get; set; }

    public string? Notes { get; set; }
}

public enum ChargeStatus
{
    Raised = 0,
    Invoiced = 1,
    Waived = 2,
}

/// <summary>A charge for damage, lost items, cleaning or refuelling found on return.</summary>
public class DamageCharge
{
    public int Id { get; set; }

    public int ContractLineId { get; set; }

    public string Description { get; set; } = "";

    public decimal Amount { get; set; }

    public ChargeStatus Status { get; set; }

    public DateTimeOffset RaisedAt { get; set; }

    public string RaisedBy { get; set; } = "";

    public int? InvoiceId { get; set; }
}
