// Built by Junaid Malik · Simam Digital
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Data;
using Simam.Hire.Domain.Billing;
using Simam.Hire.Domain.Customers;
using Simam.Hire.Domain.Hires;
using Simam.Hire.Web.Features.Catalogue;
using Simam.Hire.Web.Infrastructure;

namespace Simam.Hire.Web.Features.Customers;

/// <summary>The customer form. Replaces the legacy "Customer lookup" screen (docs/migration/customers.md).</summary>
public sealed partial class CustomerEditModel : IValidatableObject
{
    [Required(ErrorMessage = "Enter the customer name.")]
    [StringLength(200)]
    [Display(Name = "Customer name")]
    public string? Name { get; set; }

    [Display(Name = "Account type")]
    public AccountType AccountType { get; set; }

    [Required(ErrorMessage = "Enter a contact name.")]
    [StringLength(200)]
    [Display(Name = "Contact name")]
    public string? ContactName { get; set; }

    [Required(ErrorMessage = "Enter an email address.")]
    [EmailAddress(ErrorMessage = "Enter an email address like name@example.co.uk.")]
    [StringLength(200)]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Enter a phone number.")]
    [StringLength(30)]
    public string? Phone { get; set; }

    [Required(ErrorMessage = "Enter the first line of the address.")]
    [StringLength(200)]
    [Display(Name = "Address line 1")]
    public string? AddressLine1 { get; set; }

    [StringLength(200)]
    [Display(Name = "Address line 2")]
    public string? AddressLine2 { get; set; }

    [Required(ErrorMessage = "Enter the town or city.")]
    [StringLength(200)]
    [Display(Name = "Town or city")]
    public string? Town { get; set; }

    [Required(ErrorMessage = "Enter the postcode.")]
    [StringLength(10)]
    public string? Postcode { get; set; }

    [Range(0, 1000000, ErrorMessage = "Enter a credit limit between £0 and £1,000,000.")]
    [Display(Name = "Credit limit (£)")]
    public decimal CreditLimit { get; set; }

    [Display(Name = "Home depot")]
    public int? HomeDepotId { get; set; }

    [Display(Name = "On stop")]
    public bool OnStop { get; set; }

    [StringLength(200)]
    [Display(Name = "Reason for stop")]
    public string? OnStopReason { get; set; }

    [StringLength(2000)]
    public string? Notes { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Postcode is not null && !UkPostcode().IsMatch(Postcode.Trim()))
        {
            yield return new ValidationResult("Enter a real UK postcode, like LS10 1QX.", [nameof(Postcode)]);
        }

        if (Phone is not null && !UkPhone().IsMatch(Phone.Trim()))
        {
            yield return new ValidationResult("Enter a UK phone number, like 0113 496 0180 or 07700 900 314.", [nameof(Phone)]);
        }

        if (OnStop && string.IsNullOrWhiteSpace(OnStopReason))
        {
            yield return new ValidationResult("Say why the account is on stop; the counter sees this reason.", [nameof(OnStopReason)]);
        }

        if (AccountType == AccountType.Cash && CreditLimit > 0)
        {
            yield return new ValidationResult("Cash customers have no credit limit.", [nameof(CreditLimit)]);
        }
    }

    public static string NormalisePostcode(string postcode)
    {
        var compact = postcode.Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant();
        return compact.Length > 3 ? $"{compact[..^3]} {compact[^3..]}" : compact;
    }

    [GeneratedRegex(@"^[A-Za-z]{1,2}\d[A-Za-z\d]?\s*\d[A-Za-z]{2}$")]
    private static partial Regex UkPostcode();

    [GeneratedRegex(@"^(\+44\s?|0)[\d\s]{9,13}$")]
    private static partial Regex UkPhone();
}

public sealed record CustomerListItem(int Id, string AccountNumber, string Name, AccountType AccountType, string ContactName, string Town, bool OnStop, int LiveContracts, DateOnly? LastHire);

public sealed class CustomerListViewModel
{
    public required Page<CustomerListItem> Page { get; init; }

    public string? Query { get; init; }

    public bool OnStopOnly { get; init; }
}

public sealed class CustomerFormPage
{
    public required CustomerEditModel Form { get; init; }

    public required IReadOnlyList<DepotOption> Depots { get; init; }

    public int? CustomerId { get; init; }

    public string? AccountNumber { get; init; }
}

public sealed class CustomerDetailsViewModel
{
    public required Customer Customer { get; init; }

    public string? HomeDepot { get; init; }

    public required IReadOnlyList<Contracts.ContractListItem> Contracts { get; init; }

    public required IReadOnlyList<Quotes.QuoteListItem> Quotes { get; init; }

    public required IReadOnlyList<Invoice> Invoices { get; init; }

    public decimal Outstanding { get; init; }

    public int ItemsOnHire { get; init; }
}

public sealed class CustomerService(HireDbContext db, PaperworkNumbers numbers, AuditTrail audit, CatalogueService catalogue, TimeProvider clock)
{
    private const int PageSize = 25;

    public async Task<CustomerListViewModel> ListAsync(string? query, bool onStopOnly, int page, CancellationToken ct)
    {
        var q = db.Customers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(c => c.Name.Contains(term) || c.AccountNumber.Contains(term) || c.ContactName.Contains(term) || c.Postcode.Contains(term) || c.Email.Contains(term));
        }

        if (onStopOnly)
        {
            q = q.Where(c => c.OnStop);
        }

        var total = await q.CountAsync(ct);
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)PageSize)));
        var items = await q.OrderBy(c => c.Name).Skip((page - 1) * PageSize).Take(PageSize)
            .Select(c => new CustomerListItem(c.Id, c.AccountNumber, c.Name, c.AccountType, c.ContactName, c.Town, c.OnStop,
                db.Contracts.Count(x => x.CustomerId == c.Id && (x.Status == ContractStatus.Open || x.Status == ContractStatus.OnHire || x.Status == ContractStatus.PartReturned)),
                db.Contracts.Where(x => x.CustomerId == c.Id).Max(x => (DateOnly?)x.HireStart)))
            .ToListAsync(ct);
        return new CustomerListViewModel { Page = new Page<CustomerListItem>(items, page, PageSize, total), Query = query, OnStopOnly = onStopOnly };
    }

    public async Task<CustomerDetailsViewModel?> DetailsAsync(int id, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
        if (customer is null)
        {
            return null;
        }

        var today = DateOnly.FromDateTime(clock.GetLocalNow().Date);
        var contracts = await db.Contracts.AsNoTracking().Where(c => c.CustomerId == id).OrderByDescending(c => c.HireStart).Take(30)
            .Select(c => new Contracts.ContractListItem(c.Id, c.Number, customer.Name, c.Depot!.Code, c.Status, c.HireStart, c.ExpectedEnd,
                c.Lines.Count(l => l.Status != ContractLineStatus.Cancelled),
                c.ExpectedEnd < today && c.Lines.Any(l => l.Status == ContractLineStatus.OnHire)))
            .ToListAsync(ct);
        var quotes = await db.Quotes.AsNoTracking().Where(q => q.CustomerId == id).OrderByDescending(q => q.CreatedAt).Take(15)
            .Select(q => new Quotes.QuoteListItem(q.Id, q.Number, customer.Name, q.Depot!.Code, q.Status, q.Source, q.HireStart, q.HireEnd, q.ValidUntil, q.Lines.Sum(l => l.LineTotal), q.CreatedAt))
            .ToListAsync(ct);
        var invoices = await db.Invoices.AsNoTracking().Include(i => i.CreditNotes).Where(i => i.CustomerId == id).OrderByDescending(i => i.IssuedOn).Take(20).ToListAsync(ct);
        var outstanding = await db.Invoices.Where(i => i.CustomerId == id && (i.Status == InvoiceStatus.Issued || i.Status == InvoiceStatus.PartCredited))
            .SumAsync(i => i.Gross - i.CreditNotes.Sum(c => c.Gross), ct);

        return new CustomerDetailsViewModel
        {
            Customer = customer,
            HomeDepot = customer.HomeDepotId is null ? null : await db.Depots.Where(d => d.Id == customer.HomeDepotId).Select(d => d.Name).FirstOrDefaultAsync(ct),
            Contracts = contracts,
            Quotes = quotes,
            Invoices = invoices,
            Outstanding = outstanding,
            ItemsOnHire = await db.ContractLines.Where(l => l.Contract!.CustomerId == id && l.Status == ContractLineStatus.OnHire).SumAsync(l => l.Quantity, ct),
        };
    }

    public async Task<CustomerFormPage> FormAsync(CustomerEditModel form, int? id, string? accountNumber, CancellationToken ct) => new()
    {
        Form = form,
        CustomerId = id,
        AccountNumber = accountNumber,
        Depots = await catalogue.DepotsAsync(ct),
    };

    public async Task<(CustomerEditModel Form, string AccountNumber)?> EditFormAsync(int id, CancellationToken ct)
    {
        var c = await db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return c is null ? null : (new CustomerEditModel
        {
            Name = c.Name,
            AccountType = c.AccountType,
            ContactName = c.ContactName,
            Email = c.Email,
            Phone = c.Phone,
            AddressLine1 = c.AddressLine1,
            AddressLine2 = c.AddressLine2,
            Town = c.Town,
            Postcode = c.Postcode,
            CreditLimit = c.CreditLimit,
            HomeDepotId = c.HomeDepotId,
            OnStop = c.OnStop,
            OnStopReason = c.OnStopReason,
            Notes = c.Notes,
        }, c.AccountNumber);
    }

    public async Task<int> CreateAsync(CustomerEditModel form, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(form);
        var customer = new Customer { AccountNumber = await numbers.NextAccountAsync(ct), CreatedAt = clock.GetUtcNow() };
        Apply(form, customer);
        db.Customers.Add(customer);
        await db.SaveChangesAsync(ct);
        audit.Record("CustomerCreated", "Customer", customer.Id, $"{customer.AccountNumber} {customer.Name} opened as a {customer.AccountType.ToString().ToLowerInvariant()} account.");
        await db.SaveChangesAsync(ct);
        return customer.Id;
    }

    public async Task UpdateAsync(int id, CustomerEditModel form, bool canChangeCredit, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(form);
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new Domain.Hires.HireRuleException("That customer no longer exists.");
        var wasOnStop = customer.OnStop;
        var oldLimit = customer.CreditLimit;
        if (!canChangeCredit)
        {
            form.CreditLimit = customer.CreditLimit;
            form.OnStop = customer.OnStop;
            form.OnStopReason = customer.OnStopReason;
        }

        Apply(form, customer);
        var changes = new List<string>();
        if (wasOnStop != customer.OnStop)
        {
            changes.Add(customer.OnStop ? $"put on stop ({customer.OnStopReason})" : "taken off stop");
        }

        if (oldLimit != customer.CreditLimit)
        {
            changes.Add($"credit limit £{oldLimit:N0} to £{customer.CreditLimit:N0}");
        }

        audit.Record(customer.OnStop && !wasOnStop ? "CustomerOnStop" : "CustomerUpdated", "Customer", customer.Id,
            $"{customer.AccountNumber} {customer.Name} updated{(changes.Count > 0 ? ": " + string.Join("; ", changes) : "")}.");
        await db.SaveChangesAsync(ct);
    }

    private static void Apply(CustomerEditModel form, Customer customer)
    {
        customer.Name = form.Name!.Trim();
        customer.AccountType = form.AccountType;
        customer.ContactName = form.ContactName!.Trim();
        customer.Email = form.Email!.Trim().ToLowerInvariant();
        customer.Phone = form.Phone!.Trim();
        customer.AddressLine1 = form.AddressLine1!.Trim();
        customer.AddressLine2 = string.IsNullOrWhiteSpace(form.AddressLine2) ? null : form.AddressLine2.Trim();
        customer.Town = form.Town!.Trim();
        customer.Postcode = CustomerEditModel.NormalisePostcode(form.Postcode!);
        customer.CreditLimit = form.AccountType == AccountType.Cash ? 0 : form.CreditLimit;
        customer.HomeDepotId = form.HomeDepotId;
        customer.OnStop = form.OnStop;
        customer.OnStopReason = form.OnStop ? form.OnStopReason?.Trim() : null;
        customer.Notes = form.Notes;
    }
}
