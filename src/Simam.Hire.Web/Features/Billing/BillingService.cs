// Built by Junaid Malik · Simam Digital
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Data;
using Simam.Hire.Data.Procedures;
using Simam.Hire.Domain.Billing;
using Simam.Hire.Domain.Hires;
using Simam.Hire.Web.Infrastructure;

namespace Simam.Hire.Web.Features.Billing;

public sealed class InvoiceRunForm
{
    [Required(ErrorMessage = "Enter the date to invoice up to.")]
    [DataType(DataType.Date)]
    [Display(Name = "Invoice everything up to")]
    public DateOnly? PeriodTo { get; set; }
}

public sealed class CreditNoteForm
{
    [Required]
    public int InvoiceId { get; set; }

    [Required(ErrorMessage = "Enter the amount to credit.")]
    [Range(0.01, 1000000, ErrorMessage = "Enter an amount over £0.")]
    [Display(Name = "Amount to credit (£, ex VAT)")]
    public decimal? Net { get; set; }

    [Required(ErrorMessage = "Give a reason for the credit.")]
    [StringLength(500, MinimumLength = 5, ErrorMessage = "Give a reason of at least five characters.")]
    public string? Reason { get; set; }
}

public sealed record InvoiceListItem(int Id, string Number, string CustomerName, string ContractNumber, DateOnly IssuedOn, DateOnly DueOn, decimal Net, decimal Gross, InvoiceStatus Status, bool Overdue);

public sealed class InvoicingViewModel
{
    public required IReadOnlyList<InvoiceRun> Runs { get; init; }

    public required IReadOnlyList<InvoiceListItem> Invoices { get; init; }

    public required InvoiceRunForm Form { get; init; }

    public required decimal Unpaid { get; init; }

    public required decimal Overdue { get; init; }

    public required decimal DamageToInvoice { get; init; }

    public required int LinesToInvoice { get; init; }

    public InvoiceStatus? Status { get; init; }

    public string? Query { get; init; }
}

public sealed class InvoiceDetailsViewModel
{
    public required Invoice Invoice { get; init; }

    public required string ContractNumber { get; init; }

    public required CreditNoteForm CreditForm { get; init; }

    public decimal Credited => Invoice.CreditNotes.Sum(c => c.Net);

    public decimal LeftToCredit => Invoice.Net - Credited;

    public string? RunMessage { get; init; }
}

/// <summary>The invoicing run and credit notes (both stored procedures), and the invoice registers.</summary>
public sealed class BillingService(HireDbContext db, IHireProcedures procedures, SettingsStore settings, ICurrentUser user, TimeProvider clock)
{
    private DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().Date);

    public async Task<InvoicingViewModel> IndexAsync(InvoiceStatus? status, string? query, InvoiceRunForm? form, CancellationToken ct)
    {
        var today = Today;
        var q = db.Invoices.AsNoTracking();
        if (status is not null)
        {
            q = q.Where(i => i.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(i => i.Number.Contains(term) || i.Customer!.Name.Contains(term));
        }

        var invoices = await q.OrderByDescending(i => i.IssuedOn).ThenByDescending(i => i.Id).Take(100)
            .Select(i => new InvoiceListItem(i.Id, i.Number, i.Customer!.Name,
                db.Contracts.Where(c => c.Id == i.ContractId).Select(c => c.Number).First(),
                i.IssuedOn, i.DueOn, i.Net, i.Gross, i.Status,
                (i.Status == InvoiceStatus.Issued || i.Status == InvoiceStatus.PartCredited) && i.DueOn < today))
            .ToListAsync(ct);

        var open = db.Invoices.Where(i => i.Status == InvoiceStatus.Issued || i.Status == InvoiceStatus.PartCredited);
        return new InvoicingViewModel
        {
            Runs = await db.InvoiceRuns.AsNoTracking().OrderByDescending(r => r.StartedAt).Take(8).ToListAsync(ct),
            Invoices = invoices,
            Form = form ?? new InvoiceRunForm { PeriodTo = today.AddDays(-1) },
            Unpaid = await open.SumAsync(i => i.Gross - i.CreditNotes.Sum(c => c.Gross), ct),
            Overdue = await open.Where(i => i.DueOn < today).SumAsync(i => i.Gross - i.CreditNotes.Sum(c => c.Gross), ct),
            DamageToInvoice = await db.DamageCharges.Where(d => d.Status == ChargeStatus.Raised).SumAsync(d => d.Amount, ct),
            LinesToInvoice = await db.ContractLines.CountAsync(l => !l.FullyInvoiced && l.OnHireDate != null
                && (l.Status == ContractLineStatus.OnHire || l.Status == ContractLineStatus.OffHired || l.Status == ContractLineStatus.Returned), ct),
            Status = status,
            Query = query,
        };
    }

    public async Task<InvoiceRunResult> RunAsync(InvoiceRunForm form, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(form);
        var vat = await settings.GetDecimalAsync(SettingKeys.VatRatePercent, 20m, ct);
        var terms = await settings.GetIntAsync(SettingKeys.PaymentTermsDays, 30, ct);
        return await procedures.RunInvoicingAsync(form.PeriodTo!.Value, user.Name, vat, terms, ct);
    }

    public async Task<InvoiceDetailsViewModel?> InvoiceAsync(int id, int? customerId, CreditNoteForm? form, CancellationToken ct)
    {
        var invoice = await db.Invoices.AsNoTracking()
            .Include(i => i.Customer)
            .Include(i => i.Lines)
            .Include(i => i.CreditNotes)
            .AsSplitQuery()
            .FirstOrDefaultAsync(i => i.Id == id && (customerId == null || i.CustomerId == customerId), ct);
        if (invoice is null)
        {
            return null;
        }

        return new InvoiceDetailsViewModel
        {
            Invoice = invoice,
            ContractNumber = await db.Contracts.Where(c => c.Id == invoice.ContractId).Select(c => c.Number).FirstAsync(ct),
            CreditForm = form ?? new CreditNoteForm { InvoiceId = id },
            RunMessage = invoice.InvoiceRunId is null ? null : await db.InvoiceRuns.Where(r => r.Id == invoice.InvoiceRunId).Select(r => r.Message).FirstOrDefaultAsync(ct),
        };
    }

    public Task<CreditNoteResult> IssueCreditAsync(CreditNoteForm form, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(form);
        return procedures.IssueCreditNoteAsync(form.InvoiceId, form.Net!.Value, form.Reason!, user.Name, ct);
    }

    public async Task MarkPaidAsync(int id, CancellationToken ct)
    {
        var invoice = await db.Invoices.FirstOrDefaultAsync(i => i.Id == id, ct) ?? throw new HireRuleException("That invoice no longer exists.");
        if (invoice.Status is not (InvoiceStatus.Issued or InvoiceStatus.PartCredited))
        {
            throw new HireRuleException($"{invoice.Number} is {Words.Of(invoice.Status)}.");
        }

        invoice.Status = InvoiceStatus.Paid;
        db.AuditLog.Add(new Domain.Operations.AuditEntry
        {
            At = clock.GetUtcNow(),
            Actor = user.Name,
            Action = "InvoicePaid",
            EntityType = "Invoice",
            EntityId = invoice.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Summary = $"{invoice.Number} marked as paid (£{invoice.Gross:N2}).",
        });
        await db.SaveChangesAsync(ct);
    }
}
