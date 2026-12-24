// Built by Junaid Malik · Simam Digital
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Data;
using Simam.Hire.Domain.Billing;
using Simam.Hire.Domain.Customers;
using Simam.Hire.Domain.Hires;
using Simam.Hire.Domain.Operations;
using Simam.Hire.Domain.Pricing;

namespace Simam.Hire.Web.Features.Portal;

public sealed record HireOnSite(int ContractId, string ContractNumber, string ItemName, string? AssetTag, int Quantity, ContractLineStatus Status, DateOnly? OnHireDate, DateOnly ExpectedEnd, string SiteAddress, decimal ChargeToDate, bool Overdue);

public sealed class MyAccountViewModel
{
    public required Customer Customer { get; init; }

    public required IReadOnlyList<HireOnSite> OnSite { get; init; }

    public required IReadOnlyList<Contracts.ContractListItem> Bookings { get; init; }

    public required IReadOnlyList<Quotes.QuoteListItem> Quotes { get; init; }

    public required IReadOnlyList<Invoice> Invoices { get; init; }

    public decimal Outstanding { get; init; }

    public required DateOnly Today { get; init; }
}

public sealed record Persona(int Id, string Name, string Email, string Role, string? Detail);

/// <summary>The customer's own view: what is on site, bookings, quotes and invoices. Scoped to their account.</summary>
public sealed class PortalService(HireDbContext db, TimeProvider clock)
{
    public async Task<MyAccountViewModel?> AccountAsync(int customerId, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == customerId, ct);
        if (customer is null)
        {
            return null;
        }

        var today = DateOnly.FromDateTime(clock.GetLocalNow().Date);
        var out_ = await db.ContractLines.AsNoTracking()
            .Where(l => l.Contract!.CustomerId == customerId && (l.Status == ContractLineStatus.OnHire || l.Status == ContractLineStatus.OffHired))
            .OrderBy(l => l.Contract!.ExpectedEnd)
            .Select(l => new { l.ContractId, l.Contract!.Number, Item = l.Model!.Name, l.Asset!.AssetTag, l.Quantity, l.Status, l.OnHireDate, l.Contract.ExpectedEnd, l.Contract.SiteAddress, l.DayRate, l.WeekRate, l.OffHireDate })
            .ToListAsync(ct);
        var onSite = out_.Select(l => new HireOnSite(l.ContractId, l.Number, l.Item, l.AssetTag, l.Quantity, l.Status, l.OnHireDate, l.ExpectedEnd, l.SiteAddress,
                l.OnHireDate is { } on ? HireCharge.ForPeriod(l.DayRate, l.WeekRate, on, l.OffHireDate ?? today, l.Quantity) : 0,
                l.Status == ContractLineStatus.OnHire && l.ExpectedEnd < today))
            .ToList();

        var bookings = await db.Contracts.AsNoTracking().Where(c => c.CustomerId == customerId && c.Status == ContractStatus.Open)
            .OrderBy(c => c.HireStart)
            .Select(c => new Contracts.ContractListItem(c.Id, c.Number, customer.Name, c.Depot!.Code, c.Status, c.HireStart, c.ExpectedEnd, c.Lines.Count, false))
            .ToListAsync(ct);
        var quotes = await db.Quotes.AsNoTracking().Where(q => q.CustomerId == customerId && q.Status != QuoteStatus.Converted)
            .OrderByDescending(q => q.CreatedAt).Take(10)
            .Select(q => new Quotes.QuoteListItem(q.Id, q.Number, customer.Name, q.Depot!.Code, q.Status, q.Source, q.HireStart, q.HireEnd, q.ValidUntil, q.Lines.Sum(l => l.LineTotal), q.CreatedAt))
            .ToListAsync(ct);
        var invoices = await db.Invoices.AsNoTracking().Include(i => i.CreditNotes).Where(i => i.CustomerId == customerId)
            .OrderByDescending(i => i.IssuedOn).Take(12).ToListAsync(ct);

        return new MyAccountViewModel
        {
            Customer = customer,
            OnSite = onSite,
            Bookings = bookings,
            Quotes = quotes,
            Invoices = invoices,
            Outstanding = invoices.Where(i => i.Status is InvoiceStatus.Issued or InvoiceStatus.PartCredited).Sum(i => i.Gross - i.CreditNotes.Sum(c => c.Gross)),
            Today = today,
        };
    }

    /// <summary>Demo accounts for the development sign-in page.</summary>
    public async Task<IReadOnlyList<Persona>> PersonasAsync(CancellationToken ct) =>
        await db.Users.AsNoTracking().Where(u => u.IsActive)
            .OrderBy(u => u.Role == Roles.Customer).ThenBy(u => u.Role == Roles.Counter).ThenBy(u => u.Role == Roles.DepotManager).ThenBy(u => u.DisplayName)
            .Select(u => new Persona(u.Id, u.DisplayName, u.Email, u.Role,
                u.CustomerId != null ? db.Customers.Where(c => c.Id == u.CustomerId).Select(c => c.Name).FirstOrDefault()
                : db.Depots.Where(d => d.Id == u.DepotId).Select(d => d.Name).FirstOrDefault()))
            .ToListAsync(ct);

    public async Task<AppUser?> SignInAsync(int userId, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct);
        if (user is null)
        {
            return null;
        }

        user.LastSignInAt = clock.GetUtcNow();
        db.AuditLog.Add(new AuditEntry
        {
            At = clock.GetUtcNow(),
            Actor = user.DisplayName,
            Action = "SignedIn",
            EntityType = "User",
            EntityId = user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Summary = $"{user.DisplayName} signed in ({Roles.Describe(user.Role)}).",
        });
        await db.SaveChangesAsync(ct);
        return user;
    }
}
