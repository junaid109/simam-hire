// Built by Junaid Malik · Simam Digital
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Data;
using Simam.Hire.Data.Procedures;
using Simam.Hire.Domain.Catalogue;
using Simam.Hire.Domain.Hires;
using Simam.Hire.Domain.Pricing;
using Simam.Hire.Web.Infrastructure;

namespace Simam.Hire.Web.Features.Contracts;

/// <summary>Hire contracts: booking, check-out, off-hire and check-in, with condition notes and damage charges.</summary>
public sealed class ContractService(
    HireDbContext db,
    IHireProcedures procedures,
    DepotBookingLock bookings,
    PaperworkNumbers numbers,
    AuditTrail audit,
    ICurrentUser user,
    TimeProvider clock)
{
    private DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().Date);

    public async Task<Contract> CreateFromQuoteAsync(Quote quote, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(quote);
        var hireStart = quote.HireStart < Today ? Today : quote.HireStart;
        var expectedEnd = quote.HireEnd < Today ? Today : quote.HireEnd;
        await using var held = await bookings.HoldAsync(quote.DepotId, ct);
        await EnsureFreeAsync(quote.DepotId, hireStart, expectedEnd, quote.Lines.Select(l => (l.ModelId, l.Quantity)), ct);
        var contract = new Contract
        {
            Number = await numbers.NextContractAsync(ct),
            CustomerId = quote.CustomerId,
            DepotId = quote.DepotId,
            QuoteId = quote.Id,
            Status = ContractStatus.Open,
            HireStart = hireStart,
            ExpectedEnd = expectedEnd,
            SiteAddress = quote.SiteAddress ?? "To be confirmed",
            PurchaseOrder = quote.CustomerReference,
            CreatedAt = clock.GetUtcNow(),
            CreatedBy = user.Name,
        };
        foreach (var line in quote.Lines)
        {
            contract.Lines.Add(new ContractLine
            {
                ModelId = line.ModelId,
                Quantity = line.Quantity,
                DayRate = line.DayRate,
                WeekRate = line.WeekRate,
                Status = ContractLineStatus.Reserved,
            });
        }

        db.Contracts.Add(contract);
        await db.SaveChangesAsync(ct);

        quote.Status = QuoteStatus.Converted;
        quote.ContractId = contract.Id;
        audit.Record("QuoteConverted", "Quote", quote.Number, $"{quote.Number} became contract {contract.Number}.");
        audit.Record("ContractCreated", "Contract", contract.Id, $"{contract.Number} created from {quote.Number}: {contract.Lines.Count} item(s), {contract.HireStart:dd/MM/yyyy} to {contract.ExpectedEnd:dd/MM/yyyy}.");
        await db.SaveChangesAsync(ct);
        return contract;
    }

    public async Task<Contract> CreateAsync(NewContractForm form, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(form);
        var customer = await db.Customers.FindAsync([form.CustomerId!.Value], ct) ?? throw new HireRuleException("Choose a customer.");
        HireRules.EnsureCanHire(customer);
        if (form.HireStart < Today)
        {
            throw new HireRuleException("The hire start cannot be in the past.");
        }

        var ids = form.Lines.Where(l => l.ModelId is not null).Select(l => l.ModelId!.Value).ToList();
        var models = await db.Models.Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id, ct);
        await using var held = await bookings.HoldAsync(form.DepotId!.Value, ct);
        await EnsureFreeAsync(form.DepotId.Value, form.HireStart!.Value, form.ExpectedEnd!.Value,
            form.Lines.Where(l => l.ModelId is not null).Select(l => (l.ModelId!.Value, l.Quantity)), ct);
        var contract = new Contract
        {
            Number = await numbers.NextContractAsync(ct),
            CustomerId = customer.Id,
            DepotId = form.DepotId.Value,
            Status = ContractStatus.Open,
            HireStart = form.HireStart.Value,
            ExpectedEnd = form.ExpectedEnd.Value,
            SiteAddress = form.SiteAddress!,
            PurchaseOrder = form.PurchaseOrder,
            CreatedAt = clock.GetUtcNow(),
            CreatedBy = user.Name,
        };
        foreach (var input in form.Lines.Where(l => l.ModelId is not null))
        {
            var model = models[input.ModelId!.Value];

            // A serialised item is one unit per line, so each can be checked out against its own fleet number.
            var lines = model.IsSerialised ? input.Quantity : 1;
            for (var i = 0; i < lines; i++)
            {
                contract.Lines.Add(new ContractLine
                {
                    ModelId = model.Id,
                    Quantity = model.IsSerialised ? 1 : input.Quantity,
                    DayRate = model.DayRate,
                    WeekRate = input.WeekRate ?? model.WeekRate,
                    Status = ContractLineStatus.Reserved,
                });
            }
        }

        db.Contracts.Add(contract);
        await db.SaveChangesAsync(ct);
        audit.Record("ContractCreated", "Contract", contract.Id, $"{contract.Number} booked at the counter for {customer.Name}: {contract.Lines.Count} item(s).");
        await db.SaveChangesAsync(ct);
        return contract;
    }

    /// <summary>
    /// Refuses a booking for more than the depot has free on its busiest day of the hire. Accepted quotes that aren't
    /// contracts yet don't count against it; the calendar shows them and the counter decides.
    /// Call it while holding the depot's booking lock.
    /// </summary>
    private async Task EnsureFreeAsync(int depotId, DateOnly from, DateOnly to, IEnumerable<(int ModelId, int Quantity)> items, CancellationToken ct)
    {
        foreach (var item in items.GroupBy(i => i.ModelId, i => i.Quantity))
        {
            var wanted = item.Sum();
            var rows = await procedures.GetAvailabilityAsync(new AvailabilityQuery(from, to, ModelId: item.Key, DepotId: depotId), ct);
            var free = rows.SingleOrDefault()?.Available ?? 0; // no row: the depot doesn't stock it
            if (wanted <= free)
            {
                continue;
            }

            var name = await db.Models.Where(m => m.Id == item.Key).Select(m => m.Name).SingleAsync(ct);
            var stock = free == 0 ? $"No {name} is free" : $"Only {free:N0} of {name} {(free == 1 ? "is" : "are")} free";
            throw new HireRuleException($"{stock} at this depot from {from:d MMM yyyy} to {to:d MMM yyyy}; this booking needs {wanted:N0}. Change the dates or the quantity, or try another depot.");
        }
    }

    public async Task<ContractListViewModel> ListAsync(ContractStatus? status, string? query, int? depotId, CancellationToken ct)
    {
        var scoped = db.Contracts.AsNoTracking().Where(c => depotId == null || c.DepotId == depotId);
        var counts = await scoped.GroupBy(c => c.Status).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var q = status is null
            ? scoped.Where(c => c.Status == ContractStatus.Open || c.Status == ContractStatus.OnHire || c.Status == ContractStatus.PartReturned)
            : scoped.Where(c => c.Status == status);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = scoped.Where(c => c.Number.Contains(term) || c.Customer!.Name.Contains(term) || c.SiteAddress.Contains(term) || (c.PurchaseOrder != null && c.PurchaseOrder.Contains(term)));
        }

        var today = Today;
        var rows = await q.OrderByDescending(c => c.HireStart).Take(250)
            .Select(c => new ContractListItem(c.Id, c.Number, c.Customer!.Name, c.Depot!.Code, c.Status, c.HireStart, c.ExpectedEnd,
                c.Lines.Count(l => l.Status != ContractLineStatus.Cancelled),
                c.ExpectedEnd < today && c.Lines.Any(l => l.Status == ContractLineStatus.OnHire)))
            .ToListAsync(ct);
        return new ContractListViewModel { Contracts = rows, Status = status, Query = query, Counts = counts };
    }

    public async Task<ContractDetailsViewModel?> DetailsAsync(int id, int? customerId, CancellationToken ct)
    {
        var contract = await db.Contracts.AsNoTracking()
            .Include(c => c.Customer)
            .Include(c => c.Depot)
            .Include(c => c.Lines).ThenInclude(l => l.Model)
            .Include(c => c.Lines).ThenInclude(l => l.Asset)
            .Include(c => c.Lines).ThenInclude(l => l.Movements)
            .Include(c => c.Lines).ThenInclude(l => l.DamageCharges)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.Id == id && (customerId == null || c.CustomerId == customerId), ct);
        if (contract is null)
        {
            return null;
        }

        var today = Today;
        var reservedModels = contract.Lines.Where(l => l.Status == ContractLineStatus.Reserved).Select(l => l.ModelId).Distinct().ToList();
        var assets = await db.Assets.AsNoTracking()
            .Where(a => reservedModels.Contains(a.ModelId) && a.DepotId == contract.DepotId && a.Status == AssetStatus.Available)
            .OrderBy(a => a.AssetTag)
            .ToListAsync(ct);

        var lines = contract.Lines.OrderBy(l => l.Id).Select(l =>
        {
            var lastDay = l.OffHireDate ?? l.ReturnedOn ?? today;
            var days = l.OnHireDate is { } on ? HireCharge.ChargeableDays(on, lastDay) : 0;
            return new ContractLineView
            {
                Line = l,
                DaysOut = days,
                ChargeToDate = l.OnHireDate is null ? 0 : HireCharge.ForDays(l.DayRate, l.WeekRate, days) * l.Quantity,
                Overdue = l.Status == ContractLineStatus.OnHire && contract.ExpectedEnd < today,
                AvailableAssets = l.Status == ContractLineStatus.Reserved
                    ? assets.Where(a => a.ModelId == l.ModelId)
                        .Select(a => new AssetChoice(a.Id, a.AssetTag, a.HoursMeter, a.NextInspectionDue, a.NextInspectionDue < today))
                        .ToList()
                    : [],
            };
        }).ToList();

        return new ContractDetailsViewModel
        {
            Contract = contract,
            Lines = lines,
            Today = today,
            Invoices = await db.Invoices.AsNoTracking().Where(i => i.ContractId == id).OrderByDescending(i => i.IssuedOn).ToListAsync(ct),
            QuoteNumber = contract.QuoteId is null ? null : await db.Quotes.Where(q => q.Id == contract.QuoteId).Select(q => q.Number).FirstOrDefaultAsync(ct),
        };
    }

    /// <summary>Sends an item out: assigns the fleet number, records condition, starts the charge.</summary>
    public async Task CheckOutAsync(int contractId, CheckOutForm form, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(form);
        var (contract, line) = await LoadLineAsync(contractId, form.LineId, ct);
        HireRules.EnsureCanHire(contract.Customer!);
        var asset = form.AssetId is null ? null : await db.Assets.FirstOrDefaultAsync(a => a.Id == form.AssetId, ct);
        HireRules.EnsureCanCheckOut(line, asset, contract.DepotId, Today);
        if (form.HoursMeter is { } reading && asset?.HoursMeter is { } last && reading < last)
        {
            throw new HireRuleException($"The hours meter cannot go backwards: {asset.AssetTag} last read {last:N0}.");
        }

        line.Status = ContractLineStatus.OnHire;
        line.OnHireDate = Today;
        if (asset is not null)
        {
            line.AssetId = asset.Id;
            asset.Status = AssetStatus.OnHire;
            if (form.HoursMeter is { } hours)
            {
                asset.HoursMeter = hours;
            }
        }

        line.Movements.Add(new AssetMovement
        {
            Type = MovementType.CheckOut,
            At = clock.GetUtcNow(),
            RecordedBy = user.Name,
            Condition = form.Condition,
            HoursMeter = form.HoursMeter,
            FuelFull = form.FuelFull,
            Notes = form.Notes,
        });
        contract.Status = HireRules.StatusFromLines(contract.Lines);
        var what = asset?.AssetTag ?? $"{line.Quantity} x {line.Model!.Name}";
        audit.Record("CheckedOut", "Contract", contract.Id, $"{what} out on {contract.Number}, condition {form.Condition}.");
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The customer calls an item off hire: charging stops on the off-hire date.</summary>
    public async Task OffHireAsync(int contractId, OffHireForm form, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(form);
        var (contract, line) = await LoadLineAsync(contractId, form.LineId, ct);
        var date = form.OffHireDate!.Value;
        if (date > Today.AddDays(1))
        {
            throw new HireRuleException("Off-hire dates can only be today or tomorrow. Book a collection instead.");
        }

        HireRules.EnsureCanOffHire(line, date);
        line.Status = ContractLineStatus.OffHired;
        line.OffHireDate = date;
        contract.Status = HireRules.StatusFromLines(contract.Lines);
        var reference = string.IsNullOrWhiteSpace(form.Reference) ? "" : $" Ref {form.Reference}.";
        audit.Record("OffHired", "Contract", contract.Id, $"{line.Asset?.AssetTag ?? line.Model!.Name} off hire from {date:dd/MM/yyyy} on {contract.Number}.{reference}");
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The item is back in the yard: condition, meter, fuel, and any charge for damage or loss.</summary>
    public async Task CheckInAsync(int contractId, CheckInForm form, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(form);
        var (contract, line) = await LoadLineAsync(contractId, form.LineId, ct);
        HireRules.EnsureCanCheckIn(line);
        if (form.ChargeAmount is > 0 && string.IsNullOrWhiteSpace(form.ChargeDescription))
        {
            throw new HireRuleException("Say what the charge is for; it appears on the customer's invoice.");
        }

        var last = line.Movements.Where(m => m.HoursMeter != null).OrderByDescending(m => m.At).FirstOrDefault();
        if (form.HoursMeter is { } hours && last?.HoursMeter is { } before && hours < before)
        {
            throw new HireRuleException($"The hours meter cannot go backwards: it read {before:N0} when it went out.");
        }

        var returnedOn = form.ReturnedOn ?? Today;
        if (returnedOn > Today)
        {
            throw new HireRuleException("The return date cannot be in the future.");
        }

        if (line.OnHireDate is { } onHire && returnedOn < onHire)
        {
            throw new HireRuleException($"The return date cannot be before the item went out ({onHire:d MMM yyyy}).");
        }

        line.Status = ContractLineStatus.Returned;
        line.ReturnedOn = returnedOn;
        line.OffHireDate ??= returnedOn;
        if (line.Asset is { } asset)
        {
            asset.Status = form.Condition == ConditionGrade.D ? AssetStatus.Quarantined
                : form.ToWorkshop ? AssetStatus.InWorkshop
                : AssetStatus.Available;
            if (form.HoursMeter is { } h)
            {
                asset.HoursMeter = h;
            }
        }

        line.Movements.Add(new AssetMovement
        {
            Type = MovementType.CheckIn,
            At = clock.GetUtcNow(),
            RecordedBy = user.Name,
            Condition = form.Condition,
            HoursMeter = form.HoursMeter,
            FuelFull = form.FuelFull,
            Notes = form.Notes,
        });

        if (form.ChargeAmount is > 0)
        {
            line.DamageCharges.Add(new DamageCharge
            {
                Description = form.ChargeDescription!.Trim(),
                Amount = form.ChargeAmount.Value,
                Status = ChargeStatus.Raised,
                RaisedAt = clock.GetUtcNow(),
                RaisedBy = user.Name,
            });
        }

        contract.Status = HireRules.StatusFromLines(contract.Lines);
        var what = line.Asset?.AssetTag ?? $"{line.Quantity} x {line.Model!.Name}";
        var charge = form.ChargeAmount is > 0 ? $" Charge raised: £{form.ChargeAmount:N2}." : "";
        audit.Record("CheckedIn", "Contract", contract.Id, $"{what} back from {contract.Number}, condition {form.Condition}.{charge}");
        await db.SaveChangesAsync(ct);
    }

    public async Task WaiveChargeAsync(int contractId, int chargeId, CancellationToken ct)
    {
        var charge = await db.DamageCharges.FirstOrDefaultAsync(c => c.Id == chargeId, ct) ?? throw new HireRuleException("That charge no longer exists.");
        if (charge.Status != ChargeStatus.Raised)
        {
            throw new HireRuleException("Only charges that have not been invoiced can be waived. Use a credit note instead.");
        }

        charge.Status = ChargeStatus.Waived;
        audit.Record("ChargeWaived", "Contract", contractId, $"Charge \"{charge.Description}\" (£{charge.Amount:N2}) waived.");
        await db.SaveChangesAsync(ct);
    }

    private async Task<(Contract Contract, ContractLine Line)> LoadLineAsync(int contractId, int lineId, CancellationToken ct)
    {
        var contract = await db.Contracts
            .Include(c => c.Customer)
            .Include(c => c.Lines).ThenInclude(l => l.Model)
            .Include(c => c.Lines).ThenInclude(l => l.Asset)
            .Include(c => c.Lines).ThenInclude(l => l.Movements)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.Id == contractId, ct)
            ?? throw new HireRuleException("That contract no longer exists.");
        var line = contract.Lines.FirstOrDefault(l => l.Id == lineId) ?? throw new HireRuleException("That line is not on this contract.");
        return (contract, line);
    }
}
