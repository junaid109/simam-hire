// Built by Junaid Malik · Simam Digital
namespace Simam.Hire.Domain.Customers;

/// <summary>How a customer pays.</summary>
public enum AccountType
{
    /// <summary>Credit account, invoiced each period.</summary>
    Credit = 0,

    /// <summary>Pays up front at the counter; no credit limit.</summary>
    Cash = 1,
}

/// <summary>A hiring customer: a contractor, a facilities team or a member of the public.</summary>
public class Customer
{
    public int Id { get; set; }

    /// <summary>Account number shown on paperwork, for example <c>C10042</c>.</summary>
    public string AccountNumber { get; set; } = "";

    public string Name { get; set; } = "";

    public AccountType AccountType { get; set; }

    public string ContactName { get; set; } = "";

    public string Email { get; set; } = "";

    public string Phone { get; set; } = "";

    public string AddressLine1 { get; set; } = "";

    public string? AddressLine2 { get; set; }

    public string Town { get; set; } = "";

    public string Postcode { get; set; } = "";

    public decimal CreditLimit { get; set; }

    /// <summary>On stop: no new contracts or check-outs until accounts clear it.</summary>
    public bool OnStop { get; set; }

    public string? OnStopReason { get; set; }

    public int? HomeDepotId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string? Notes { get; set; }
}
