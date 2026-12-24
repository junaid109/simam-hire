// Built by Junaid Malik · Simam Digital
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Data;
using Simam.Hire.Domain.Catalogue;
using Simam.Hire.Domain.Hires;
using Simam.Hire.Domain.Pricing;
using Simam.Hire.Web.Features.Catalogue;
using Simam.Hire.Web.Features.Contracts;
using Simam.Hire.Web.Infrastructure;

namespace Simam.Hire.Web.Features.Quotes;

/// <summary>Quotes from request (portal) or counter, through pricing and sending, to a contract.</summary>
public sealed class QuoteService(
    HireDbContext db,
    PaperworkNumbers numbers,
    AuditTrail audit,
    SettingsStore settings,
    ICurrentUser user,
    CatalogueService catalogue,
    ContractService contracts,
    TimeProvider clock)
{
    private DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().Date);

    public async Task<QuoteFormPage<TForm>> FormPageAsync<TForm>(TForm form, int? quoteId, string? number, bool withCustomers, CancellationToken ct)
        where TForm : QuoteFormBase
    {
        ArgumentNullException.ThrowIfNull(form);
        form.PadLines(Math.Max(4, form.Lines.Count + 1));
        var index = await catalogue.IndexAsync(null, null, ct);
        return new QuoteFormPage<TForm>
        {
            Form = form,
            Depots = await catalogue.DepotsAsync(ct),
            Models = index.Models,
            QuoteId = quoteId,
            QuoteNumber = number,
            Customers = withCustomers
                ? await db.Customers.AsNoTracking().OrderBy(c => c.Name).Select(c => new CustomerOption(c.Id, c.AccountNumber, c.Name, c.OnStop)).ToListAsync(ct)
                : [],
        };
    }

    /// <summary>A customer's portal request. Priced at list rates; the counter reviews it before it is sent.</summary>
    public async Task<Quote> RequestAsync(int customerId, QuoteRequestForm form, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(form);
        if (!await settings.GetBoolAsync(SettingKeys.PortalRequestsEnabled, true, ct))
        {
            throw new HireRuleException("Online quote requests are switched off at the moment. Please call your depot.");
        }

        if (form.HireStart < Today)
        {
            throw new HireRuleException("The hire start cannot be in the past.");
        }

        var quote = await BuildAsync(customerId, form, QuoteStatus.Requested, QuoteSource.Portal, form.CustomerReference, allowRateOverride: false, ct);
        audit.Record("QuoteRequested", "Quote", quote.Number, $"{quote.Number} requested on the portal by {user.Name}: {quote.Lines.Count} item(s).");
        await db.SaveChangesAsync(ct);
        return quote;
    }

    /// <summary>The counter raises a draft quote.</summary>
    public async Task<Quote> CreateAsync(QuoteForm form, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(form);
        var quote = await BuildAsync(form.CustomerId!.Value, form, QuoteStatus.Draft, form.Source, form.CustomerReference, allowRateOverride: true, ct);
        audit.Record("QuoteCreated", "Quote", quote.Number, $"{quote.Number} drafted for customer {quote.CustomerId}: £{quote.NetTotal:N2} net.");
        await db.SaveChangesAsync(ct);
        return quote;
    }

    /// <summary>Re-prices a requested or draft quote: dates, items, quantities and agreed rates.</summary>
    public async Task UpdateAsync(int id, QuoteForm form, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(form);
        var quote = await db.Quotes.Include(q => q.Lines).FirstOrDefaultAsync(q => q.Id == id, ct)
            ?? throw new HireRuleException("That quote no longer exists.");
        if (!HireRules.CanPrice(quote))
        {
            throw new HireRuleException($"{quote.Number} is {Words.Of(quote.Status)} and can no longer be changed.");
        }

        quote.CustomerId = form.CustomerId!.Value;
        quote.DepotId = form.DepotId!.Value;
        quote.HireStart = form.HireStart!.Value;
        quote.HireEnd = form.HireEnd!.Value;
        quote.SiteAddress = form.SiteAddress;
        quote.CustomerReference = form.CustomerReference;
        quote.Notes = form.Notes;
        quote.Status = QuoteStatus.Draft;
        db.QuoteLines.RemoveRange(quote.Lines);
        quote.Lines.Clear();
        await AddLinesAsync(quote, form.ChosenLines, allowRateOverride: true, ct);
        audit.Record("QuotePriced", "Quote", quote.Number, $"{quote.Number} priced at £{quote.NetTotal:N2} net.");
        await db.SaveChangesAsync(ct);
    }

    public async Task<QuoteListViewModel> ListAsync(QuoteStatus? status, int? depotId, CancellationToken ct)
    {
        var scoped = db.Quotes.AsNoTracking().Where(q => depotId == null || q.DepotId == depotId);
        var counts = await scoped.GroupBy(q => q.Status).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var query = status is null
            ? scoped.Where(q => q.Status == QuoteStatus.Requested || q.Status == QuoteStatus.Draft || q.Status == QuoteStatus.Sent || q.Status == QuoteStatus.Accepted)
            : scoped.Where(q => q.Status == status);
        var quotes = await query
            .OrderByDescending(q => q.CreatedAt)
            .Take(200)
            .Select(q => new QuoteListItem(q.Id, q.Number, q.Customer!.Name, q.Depot!.Code, q.Status, q.Source, q.HireStart, q.HireEnd, q.ValidUntil,
                q.Lines.Sum(l => l.LineTotal), q.CreatedAt))
            .ToListAsync(ct);
        return new QuoteListViewModel { Quotes = quotes, Status = status, Counts = counts };
    }

    public async Task<QuoteDetailsViewModel?> DetailsAsync(int id, int? customerId, CancellationToken ct)
    {
        var quote = await db.Quotes.AsNoTracking()
            .Include(q => q.Customer)
            .Include(q => q.Depot)
            .Include(q => q.Lines).ThenInclude(l => l.Model)
            .AsSplitQuery()
            .FirstOrDefaultAsync(q => q.Id == id && (customerId == null || q.CustomerId == customerId), ct);
        if (quote is null)
        {
            return null;
        }

        var rate = await settings.GetDecimalAsync(SettingKeys.VatRatePercent, 20m, ct);
        var contract = quote.ContractId is null ? null : await db.Contracts.Where(c => c.Id == quote.ContractId).Select(c => c.Number).FirstOrDefaultAsync(ct);
        return new QuoteDetailsViewModel
        {
            Quote = quote,
            VatRatePercent = rate,
            Vat = HireCharge.Vat(quote.NetTotal, rate),
            ContractNumber = contract,
            Today = Today,
        };
    }

    public async Task<QuoteForm?> EditFormAsync(int id, CancellationToken ct)
    {
        var q = await db.Quotes.AsNoTracking().Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == id, ct);
        return q is null ? null : new QuoteForm
        {
            CustomerId = q.CustomerId,
            DepotId = q.DepotId,
            HireStart = q.HireStart,
            HireEnd = q.HireEnd,
            SiteAddress = q.SiteAddress,
            CustomerReference = q.CustomerReference,
            Notes = q.Notes,
            Source = q.Source,
            Lines = q.Lines.Select(l => new QuoteLineInput { ModelId = l.ModelId, Quantity = l.Quantity, WeekRate = l.WeekRate }).ToList(),
        };
    }

    public async Task SendAsync(int id, CancellationToken ct)
    {
        var quote = await LoadAsync(id, ct);
        if (!HireRules.CanSend(quote))
        {
            throw new HireRuleException($"{quote.Number} needs at least one priced item before it can be sent.");
        }

        var validity = await settings.GetIntAsync(SettingKeys.QuoteValidityDays, 14, ct);
        quote.Status = QuoteStatus.Sent;
        quote.ValidUntil = Today.AddDays(validity);
        audit.Record("QuoteSent", "Quote", quote.Number, $"{quote.Number} sent, valid until {quote.ValidUntil:dd/MM/yyyy}.");
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The customer accepts (on the portal, or by phone through the counter).</summary>
    public async Task AcceptAsync(int id, int? customerId, CancellationToken ct)
    {
        var quote = await LoadAsync(id, ct);
        if (customerId is not null && quote.CustomerId != customerId)
        {
            throw new HireRuleException("That quote is not on your account.");
        }

        if (!HireRules.CanAccept(quote, Today))
        {
            throw new HireRuleException(quote.Status == QuoteStatus.Sent
                ? $"{quote.Number} expired on {quote.ValidUntil:d MMM yyyy}. Ask the depot to re-quote."
                : $"{quote.Number} is {Words.Of(quote.Status)}; only sent quotes can be accepted.");
        }

        quote.Status = QuoteStatus.Accepted;
        audit.Record("QuoteAccepted", "Quote", quote.Number, $"{quote.Number} accepted by {user.Name}.");
        await db.SaveChangesAsync(ct);
    }

    public async Task DeclineAsync(int id, CancellationToken ct)
    {
        var quote = await LoadAsync(id, ct);
        if (quote.Status is QuoteStatus.Converted or QuoteStatus.Declined or QuoteStatus.Expired)
        {
            throw new HireRuleException($"{quote.Number} is already {Words.Of(quote.Status)}.");
        }

        quote.Status = QuoteStatus.Declined;
        audit.Record("QuoteDeclined", "Quote", quote.Number, $"{quote.Number} marked as declined.");
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Turns a sent or accepted quote into a contract with its lines reserved.</summary>
    public async Task<int> ConvertAsync(int id, CancellationToken ct)
    {
        var quote = await db.Quotes.Include(q => q.Lines).Include(q => q.Customer).FirstOrDefaultAsync(q => q.Id == id, ct)
            ?? throw new HireRuleException("That quote no longer exists.");
        HireRules.EnsureCanConvert(quote, quote.Customer!, Today);
        var contract = await contracts.CreateFromQuoteAsync(quote, ct);
        return contract.Id;
    }

    private async Task<Quote> LoadAsync(int id, CancellationToken ct) =>
        await db.Quotes.Include(q => q.Lines).FirstOrDefaultAsync(q => q.Id == id, ct)
        ?? throw new HireRuleException("That quote no longer exists.");

    private async Task<Quote> BuildAsync(int customerId, QuoteFormBase form, QuoteStatus status, QuoteSource source, string? reference, bool allowRateOverride, CancellationToken ct)
    {
        var customer = await db.Customers.FindAsync([customerId], ct) ?? throw new HireRuleException("Choose a customer.");
        var validity = await settings.GetIntAsync(SettingKeys.QuoteValidityDays, 14, ct);
        var quote = new Quote
        {
            Number = await numbers.NextQuoteAsync(ct),
            CustomerId = customer.Id,
            DepotId = form.DepotId!.Value,
            Status = status,
            Source = source,
            HireStart = form.HireStart!.Value,
            HireEnd = form.HireEnd!.Value,
            ValidUntil = Today.AddDays(validity),
            SiteAddress = form.SiteAddress,
            CustomerReference = reference,
            Notes = form.Notes,
            CreatedAt = clock.GetUtcNow(),
            CreatedBy = user.Name,
        };
        await AddLinesAsync(quote, form.ChosenLines, allowRateOverride, ct);
        db.Quotes.Add(quote);
        return quote;
    }

    private async Task AddLinesAsync(Quote quote, IReadOnlyList<QuoteLineInput> lines, bool allowRateOverride, CancellationToken ct)
    {
        var ids = lines.Select(l => l.ModelId!.Value).ToList();
        var models = await db.Models.Where(m => ids.Contains(m.Id) && m.IsActive).ToDictionaryAsync(m => m.Id, ct);
        foreach (var input in lines)
        {
            if (!models.TryGetValue(input.ModelId!.Value, out EquipmentModel? model))
            {
                throw new HireRuleException("One of the items is no longer in the catalogue.");
            }

            var weekRate = allowRateOverride && input.WeekRate is { } agreed ? agreed : model.WeekRate;
            quote.Lines.Add(new QuoteLine
            {
                ModelId = model.Id,
                Quantity = input.Quantity,
                DayRate = model.DayRate,
                WeekRate = weekRate,
                LineTotal = HireCharge.ForPeriod(model.DayRate, weekRate, quote.HireStart, quote.HireEnd, input.Quantity),
            });
        }
    }
}
