// Built by Junaid Malik · Simam Digital
using Simam.Hire.Domain.Catalogue;
using Simam.Hire.Domain.Customers;

namespace Simam.Hire.Domain.Hires;

/// <summary>A business rule said no. The message is written for the person at the counter.</summary>
public sealed class HireRuleException(string message) : Exception(message);

/// <summary>Rules for moving quotes and contracts through their lifecycles.</summary>
public static class HireRules
{
    public static bool CanPrice(Quote quote) => quote.Status is QuoteStatus.Requested or QuoteStatus.Draft;

    public static bool CanSend(Quote quote) =>
        quote.Status is QuoteStatus.Requested or QuoteStatus.Draft && quote.Lines.Count > 0 && quote.Lines.All(l => l.LineTotal > 0);

    public static bool CanAccept(Quote quote, DateOnly today) =>
        quote.Status == QuoteStatus.Sent && today <= quote.ValidUntil;

    public static bool CanConvert(Quote quote) => quote.Status is QuoteStatus.Accepted or QuoteStatus.Sent;

    /// <summary>Checks a quote can become a contract for this customer today.</summary>
    public static void EnsureCanConvert(Quote quote, Customer customer, DateOnly today)
    {
        if (!CanConvert(quote))
        {
            throw new HireRuleException($"Quote {quote.Number} is {quote.Status}; only sent or accepted quotes can become contracts.");
        }

        if (today > quote.ValidUntil)
        {
            throw new HireRuleException($"Quote {quote.Number} expired on {quote.ValidUntil:d MMM yyyy}. Re-price it first.");
        }

        EnsureCanHire(customer);
    }

    /// <summary>Customers on stop cannot take new hires.</summary>
    public static void EnsureCanHire(Customer customer)
    {
        if (customer.OnStop)
        {
            var reason = string.IsNullOrWhiteSpace(customer.OnStopReason) ? "" : $" ({customer.OnStopReason})";
            throw new HireRuleException($"{customer.Name} is on stop{reason}. Accounts must clear the stop before anything goes out.");
        }
    }

    /// <summary>Checks a serialised unit can go out on a contract line.</summary>
    public static void EnsureCanCheckOut(ContractLine line, Asset? asset, int contractDepotId, DateOnly today)
    {
        if (line.Status != ContractLineStatus.Reserved)
        {
            throw new HireRuleException("This line has already been checked out.");
        }

        if (line.Model is { IsSerialised: false })
        {
            return;
        }

        if (asset is null)
        {
            throw new HireRuleException("Choose the fleet number going out.");
        }

        if (asset.ModelId != line.ModelId)
        {
            throw new HireRuleException($"{asset.AssetTag} is not the model on this line.");
        }

        if (asset.Status != AssetStatus.Available)
        {
            throw new HireRuleException($"{asset.AssetTag} is {Describe(asset.Status)} and cannot go out.");
        }

        if (asset.DepotId != contractDepotId)
        {
            throw new HireRuleException($"{asset.AssetTag} is held at another depot. Transfer it first.");
        }

        if (asset.NextInspectionDue is { } due && due < today)
        {
            throw new HireRuleException($"{asset.AssetTag} is overdue its inspection (due {due:d MMM yyyy}).");
        }
    }

    /// <summary>Checks an item can be called off hire on a date.</summary>
    public static void EnsureCanOffHire(ContractLine line, DateOnly offHireDate)
    {
        if (line.Status != ContractLineStatus.OnHire)
        {
            throw new HireRuleException("Only items on hire can be called off.");
        }

        if (line.OnHireDate is { } onHire && offHireDate < onHire)
        {
            throw new HireRuleException($"The off-hire date cannot be before the on-hire date ({onHire:d MMM yyyy}).");
        }

        if (line.InvoicedThrough is { } invoiced && offHireDate < invoiced)
        {
            throw new HireRuleException($"This item is already invoiced to {invoiced:d MMM yyyy}. Off-hire on or after that date, or raise a credit note.");
        }
    }

    public static void EnsureCanCheckIn(ContractLine line)
    {
        if (line.Status is not (ContractLineStatus.OnHire or ContractLineStatus.OffHired))
        {
            throw new HireRuleException("Only items that are out can be checked in.");
        }
    }

    /// <summary>The contract status that follows from its lines.</summary>
    public static ContractStatus StatusFromLines(IReadOnlyCollection<ContractLine> lines)
    {
        var live = lines.Where(l => l.Status != ContractLineStatus.Cancelled).ToList();
        if (live.Count == 0)
        {
            return ContractStatus.Cancelled;
        }

        if (live.All(l => l.Status == ContractLineStatus.Reserved))
        {
            return ContractStatus.Open;
        }

        if (live.All(l => l.Status == ContractLineStatus.Returned))
        {
            return ContractStatus.Closed;
        }

        return live.Any(l => l.Status == ContractLineStatus.Returned) ? ContractStatus.PartReturned : ContractStatus.OnHire;
    }

    public static string Describe(AssetStatus status) => status switch
    {
        AssetStatus.Available => "available",
        AssetStatus.OnHire => "on hire",
        AssetStatus.InWorkshop => "in the workshop",
        AssetStatus.Quarantined => "quarantined",
        AssetStatus.Retired => "retired",
        _ => status.ToString(),
    };
}
