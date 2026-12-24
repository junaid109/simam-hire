// Built by Junaid Malik · Simam Digital
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Simam.Hire.Data.Procedures;
using Simam.Hire.Domain.Billing;
using Simam.Hire.Domain.Catalogue;
using Simam.Hire.Domain.Customers;
using Simam.Hire.Domain.Hires;
using Simam.Hire.Domain.Operations;
using Simam.Hire.Domain.Pricing;

namespace Simam.Hire.Data.Seeding;

/// <summary>
/// Fills an empty database with Kestrelmoor Hire, a fictional four-depot hire firm, and about four months of trading
/// history relative to today: contracts out, back, overdue and booked ahead; quotes at every stage; monthly invoicing
/// runs (through the real stored procedure); credit notes; job runs and an audit trail. Deterministic: the same seed
/// gives the same data, shifted to the current date. Runs only in Development and only against an empty database.
/// </summary>
public sealed partial class DemoDataSeeder(HireDbContext db, ProcedureGateway procedures, TimeProvider clock, ILogger<DemoDataSeeder> logger)
{
    public const string CompanyName = "Kestrelmoor Hire";

    private static readonly int[] HireLengths = [1, 1, 2, 3, 3, 5, 5, 7, 7, 7, 10, 14, 14, 14, 21, 28, 35, 42];

    private static readonly string[] CheckInNotes =
    [
        "Returned clean, no damage.",
        "General wear only.",
        "Light mud on tracks, washed down in the yard.",
        "All accessories returned.",
        "Returned with half a tank; refuel charge waived (regular customer).",
    ];

    private static readonly (string Note, string Charge, decimal Amount)[] DamageFindings =
    [
        ("Bucket teeth missing (2).", "Replacement bucket teeth x2", 48.00m),
        ("Returned without fuel.", "Refuelling: diesel, 30 litres plus service charge", 72.50m),
        ("Cracked guard on blade housing.", "Blade guard replacement", 95.00m),
        ("Heavy concrete residue on deck.", "Specialist cleaning, 1.5 hours", 67.50m),
        ("Charger lead missing.", "Replacement charger lead", 38.00m),
        ("Damaged mast lighting head.", "LED head replacement and labour", 186.00m),
    ];

    private readonly Random rng = new(4127);
    private readonly Dictionary<int, string> depotCodes = [];
    private DateOnly today;

    public async Task<bool> SeedIfEmptyAsync(CancellationToken ct)
    {
        if (await db.Depots.AnyAsync(ct))
        {
            return false;
        }

        today = DateOnly.FromDateTime(clock.GetLocalNow().Date);
        LogSeeding(logger, today);

        var depots = await SeedReferenceDataAsync(ct);
        var customers = await SeedCustomersAndUsersAsync(depots, ct);
        await SeedHistoryAsync(depots, customers, ct);
        await SeedOperationsAsync(ct);
        return true;
    }

    private async Task<Dictionary<string, Depot>> SeedReferenceDataAsync(CancellationToken ct)
    {
        var depots = DemoCatalogue.Depots.Select(d => new Depot
        {
            Code = d.Code,
            Name = d.Name,
            Town = d.Town,
            Postcode = d.Postcode,
            Phone = d.Phone,
        }).ToList();
        db.Depots.AddRange(depots);

        var sort = 0;
        var categories = DemoCatalogue.Categories.Select(c => new EquipmentCategory
        {
            Slug = c.Slug,
            Name = c.Name,
            Icon = c.Icon,
            Summary = c.Summary,
            SortOrder = sort += 10,
        }).ToDictionary(c => c.Slug);
        db.Categories.AddRange(categories.Values);
        await db.SaveChangesAsync(ct);

        foreach (var seed in DemoCatalogue.Models)
        {
            var model = new EquipmentModel
            {
                CategoryId = categories[seed.Category].Id,
                Code = seed.Code,
                Name = seed.Name,
                DayRate = seed.Day,
                WeekRate = seed.Week,
                Deposit = seed.Deposit,
                Description = seed.Description,
                Specifications = seed.Specs,
                TicketRequired = seed.Ticket,
                IsSerialised = seed.Serialised,
            };
            db.Models.Add(model);
            await db.SaveChangesAsync(ct);

            var units = seed.UnitsPerDepot ?? [2, 1, 1, 1];
            var fleetNumber = 1;
            for (var d = 0; d < depots.Count; d++)
            {
                if (!seed.Serialised)
                {
                    if (units[d] > 0)
                    {
                        db.BulkStock.Add(new BulkStock { ModelId = model.Id, DepotId = depots[d].Id, Quantity = units[d] });
                    }

                    continue;
                }

                for (var u = 0; u < units[d]; u++)
                {
                    var lifting = seed.Category is "access-platforms" or "lifting-handling";
                    var last = today.AddDays(-rng.Next(5, lifting ? 170 : 330));
                    db.Assets.Add(new Asset
                    {
                        ModelId = model.Id,
                        DepotId = depots[d].Id,
                        AssetTag = $"{seed.Code.Replace("-", "", StringComparison.Ordinal)}-{fleetNumber++:00}",
                        SerialNumber = SerialFor(seed.Code),
                        Status = AssetStatus.Available,
                        HoursMeter = seed.Category is "earthmoving" or "lifting-handling" or "power-lighting" ? rng.Next(180, 4200) : null,
                        LastInspection = last,
                        NextInspectionDue = last.AddMonths(lifting ? 6 : 12),
                        PurchasedOn = today.AddDays(-rng.Next(200, 2400)),
                    });
                }
            }
        }

        await db.SaveChangesAsync(ct);
        foreach (var depot in depots)
        {
            depotCodes[depot.Id] = depot.Code;
        }

        return depots.ToDictionary(d => d.Code);
    }

    private string SerialFor(string code)
    {
        const string alphabet = "ABCDEFGHJKLMNPRSTUVWXYZ";
        var prefix = $"{alphabet[rng.Next(alphabet.Length)]}{alphabet[rng.Next(alphabet.Length)]}";
        return $"{prefix}{code[..3]}{rng.Next(10, 99)}-{rng.Next(100000, 999999)}";
    }

    private async Task<List<Customer>> SeedCustomersAndUsersAsync(Dictionary<string, Depot> depots, CancellationToken ct)
    {
        var customers = new List<Customer>();
        var account = 10000;
        foreach (var seed in DemoPeople.Customers)
        {
            var parts = seed.Address.Split(", ", 2);
            var local = seed.Domain == "mail.example"
                ? seed.Contact.ToLowerInvariant().Replace(' ', '.')
                : seed.Contact.Split(' ')[0].ToLowerInvariant();
            customers.Add(new Customer
            {
                AccountNumber = $"C{account += 7}",
                Name = seed.Name,
                AccountType = seed.Type,
                ContactName = seed.Contact,
                Email = $"{local}@{seed.Domain}",
                Phone = seed.Phone,
                AddressLine1 = parts[0],
                AddressLine2 = parts.Length > 1 ? parts[1] : null,
                Town = seed.Town,
                Postcode = seed.Postcode,
                CreditLimit = seed.CreditLimit,
                OnStop = seed.OnStopReason is not null,
                OnStopReason = seed.OnStopReason,
                HomeDepotId = depots[seed.HomeDepot].Id,
                CreatedAt = At(today.AddDays(-rng.Next(150, 1500)), 10),
            });
        }

        db.Customers.AddRange(customers);
        await db.SaveChangesAsync(ct);

        var byName = customers.ToDictionary(c => c.Name);
        foreach (var u in DemoPeople.Users)
        {
            db.Users.Add(new AppUser
            {
                DisplayName = u.Name,
                Email = u.Email,
                Role = u.Role,
                DepotId = u.Depot is null ? null : depots[u.Depot].Id,
                CustomerId = u.CustomerName is null ? null : byName[u.CustomerName].Id,
                CreatedAt = At(today.AddDays(-rng.Next(60, 700)), 9),
                LastSignInAt = At(today.AddDays(-rng.Next(0, 6)), rng.Next(7, 17)),
            });
        }

        await db.SaveChangesAsync(ct);
        return customers;
    }

    private sealed record Booking(DateOnly Start, DateOnly End);

    private async Task SeedHistoryAsync(Dictionary<string, Depot> depots, List<Customer> customers, CancellationToken ct)
    {
        var models = await db.Models.Include(m => m.Category).ToListAsync(ct);
        var assets = await db.Assets.ToListAsync(ct);
        var busy = assets.ToDictionary(a => a.Id, _ => new List<Booking>());
        var depotList = depots.Values.OrderBy(d => d.Id).ToList();
        var depotWeights = new[] { 0, 0, 0, 0, 1, 1, 2, 2, 3 }; // Leeds is the busiest branch
        var contracts = new List<Contract>();

        for (var i = 0; i < 190; i++)
        {
            var start = today.AddDays(rng.Next(-128, 15));
            var length = HireLengths[rng.Next(HireLengths.Length)];
            var expectedEnd = start.AddDays(length - 1);
            var depot = depotList[depotWeights[rng.Next(depotWeights.Length)]];
            var live = expectedEnd >= today.AddDays(-14);
            var candidates = customers.Where(c => !(live && c.OnStop)).ToList();
            var homeFirst = candidates.Where(c => c.HomeDepotId == depot.Id).ToList();
            var customer = homeFirst.Count > 0 && rng.NextDouble() < 0.8
                ? homeFirst[rng.Next(homeFirst.Count)]
                : candidates[rng.Next(candidates.Count)];

            // Decide how the hire turned out, relative to today.
            var outcome = Outcome(start, expectedEnd);
            var returnedOn = outcome == ContractLineStatus.Returned
                ? Clamp(expectedEnd.AddDays(rng.Next(-1, 3)), start, today.AddDays(-1))
                : (DateOnly?)null;
            var offHire = outcome switch
            {
                ContractLineStatus.Returned => Clamp(returnedOn!.Value.AddDays(-rng.Next(0, 2)), start, returnedOn.Value),
                ContractLineStatus.OffHired => Clamp(expectedEnd < today ? expectedEnd : today.AddDays(-1), start, today),
                _ => (DateOnly?)null,
            };
            var occupiedTo = outcome switch
            {
                ContractLineStatus.Returned => returnedOn!.Value,
                ContractLineStatus.OnHire or ContractLineStatus.OffHired => expectedEnd > today ? expectedEnd : today,
                _ => expectedEnd,
            };

            var contract = new Contract
            {
                CustomerId = customer.Id,
                Customer = customer,
                DepotId = depot.Id,
                HireStart = start,
                ExpectedEnd = expectedEnd,
                SiteAddress = SiteFor(customer),
                PurchaseOrder = customer.AccountType == AccountType.Credit && rng.NextDouble() < 0.7 ? $"PO-{rng.Next(10000, 99999)}" : null,
                CreatedAt = Booked(start.AddDays(-rng.Next(0, 6)), rng.Next(8, 17)),
                CreatedBy = Staff(depot),
            };

            var lineCount = rng.NextDouble() switch { < 0.6 => 1, < 0.9 => 2, _ => 3 };
            for (var l = 0; l < lineCount; l++)
            {
                var model = models[rng.Next(models.Count)];
                var line = new ContractLine
                {
                    ModelId = model.Id,
                    Model = model,
                    Quantity = model.IsSerialised ? 1 : rng.Next(2, 9) * 5,
                    DayRate = model.DayRate,
                    WeekRate = Discount(model.WeekRate, customer),
                    Status = outcome,
                    OnHireDate = outcome == ContractLineStatus.Reserved ? null : start,
                    OffHireDate = offHire,
                    ReturnedOn = returnedOn,
                };

                if (model.IsSerialised)
                {
                    var free = assets.Where(a => a.ModelId == model.Id && a.DepotId == depot.Id
                            && busy[a.Id].All(b => !HireCharge.Overlaps(b.Start, b.End, start, occupiedTo.AddDays(1))))
                        .ToList();
                    if (free.Count == 0 || contract.Lines.Any(x => x.ModelId == model.Id))
                    {
                        continue;
                    }

                    var asset = free[rng.Next(free.Count)];
                    busy[asset.Id].Add(new Booking(start, occupiedTo.AddDays(1)));
                    if (outcome != ContractLineStatus.Reserved)
                    {
                        line.AssetId = asset.Id;
                        line.Asset = asset;
                    }
                }

                AddMovements(line, depot, outcome);
                contract.Lines.Add(line);
            }

            if (contract.Lines.Count == 0)
            {
                continue;
            }

            contract.Status = HireRules.StatusFromLines(contract.Lines);
            contracts.Add(contract);
        }

        foreach (var contract in contracts.OrderBy(c => c.HireStart))
        {
            contract.Number = $"HC-{await NextAsync("ContractNumbers", ct):000000}";
        }

        db.Contracts.AddRange(contracts);
        await db.SaveChangesAsync(ct);

        foreach (var asset in assets)
        {
            asset.Status = AssetStatus.Available;
        }

        var outNow = contracts.SelectMany(c => c.Lines)
            .Where(l => l.AssetId is not null && l.Status is ContractLineStatus.OnHire or ContractLineStatus.OffHired)
            .Select(l => l.AssetId!.Value)
            .ToHashSet();
        foreach (var asset in assets.Where(a => outNow.Contains(a.Id)))
        {
            asset.Status = AssetStatus.OnHire;
        }

        var idle = assets.Where(a => a.Status == AssetStatus.Available).OrderBy(_ => rng.Next()).ToList();
        foreach (var asset in idle.Take(5))
        {
            asset.Status = AssetStatus.InWorkshop;
        }

        idle[5].Status = AssetStatus.Quarantined;
        idle[6].NextInspectionDue = today.AddDays(-3);
        idle[7].NextInspectionDue = today.AddDays(-9);
        idle[8].Status = AssetStatus.Retired;
        await db.SaveChangesAsync(ct);

        await SeedQuotesAsync(contracts, customers, depotList, models, ct);
        await SeedBillingAsync(contracts, ct);
        await SeedAuditAsync(contracts, ct);
    }

    private ContractLineStatus Outcome(DateOnly start, DateOnly expectedEnd)
    {
        if (start > today)
        {
            return ContractLineStatus.Reserved;
        }

        if (start == today)
        {
            return rng.NextDouble() < 0.6 ? ContractLineStatus.Reserved : ContractLineStatus.OnHire;
        }

        if (expectedEnd >= today)
        {
            return rng.NextDouble() < 0.06 ? ContractLineStatus.OffHired : ContractLineStatus.OnHire;
        }

        var r = rng.NextDouble();
        if (expectedEnd >= today.AddDays(-10) && r < 0.12)
        {
            return ContractLineStatus.OnHire; // overdue
        }

        return expectedEnd >= today.AddDays(-4) && r < 0.25 ? ContractLineStatus.OffHired : ContractLineStatus.Returned;
    }

    private void AddMovements(ContractLine line, Depot depot, ContractLineStatus outcome)
    {
        if (outcome == ContractLineStatus.Reserved)
        {
            return;
        }

        var hours = line.Asset?.HoursMeter;
        line.Movements.Add(new AssetMovement
        {
            Type = MovementType.CheckOut,
            At = At(line.OnHireDate!.Value, rng.Next(7, 10)),
            RecordedBy = Staff(depot),
            Condition = rng.NextDouble() < 0.7 ? ConditionGrade.A : ConditionGrade.B,
            HoursMeter = hours,
            FuelFull = true,
            Notes = rng.NextDouble() < 0.3 ? "Walk-round done with the driver. Operator manual and keys handed over." : null,
        });

        if (outcome != ContractLineStatus.Returned)
        {
            return;
        }

        var damaged = rng.NextDouble() < 0.12;
        var finding = DamageFindings[rng.Next(DamageFindings.Length)];
        var used = hours is null ? (int?)null : (line.ReturnedOn!.Value.DayNumber - line.OnHireDate!.Value.DayNumber + 1) * rng.Next(3, 8);
        if (line.Asset is not null && used is not null)
        {
            line.Asset.HoursMeter = hours + used;
        }

        line.Movements.Add(new AssetMovement
        {
            Type = MovementType.CheckIn,
            At = At(line.ReturnedOn!.Value, rng.Next(12, 17)),
            RecordedBy = Staff(depot),
            Condition = damaged ? ConditionGrade.C : ConditionGrade.B,
            HoursMeter = hours + used,
            FuelFull = !damaged || !finding.Note.Contains("fuel", StringComparison.Ordinal),
            Notes = damaged ? finding.Note : CheckInNotes[rng.Next(CheckInNotes.Length)],
        });

        if (damaged)
        {
            line.DamageCharges.Add(new DamageCharge
            {
                Description = finding.Charge,
                Amount = finding.Amount,
                Status = ChargeStatus.Raised,
                RaisedAt = At(line.ReturnedOn.Value, 16),
                RaisedBy = Staff(depot),
            });
        }
    }

    private async Task SeedQuotesAsync(List<Contract> contracts, List<Customer> customers, List<Depot> depots, List<EquipmentModel> models, CancellationToken ct)
    {
        var quotes = new List<Quote>();

        // Most contracts started life as a quote.
        foreach (var contract in contracts.Where(_ => rng.NextDouble() < 0.55))
        {
            var created = DateOnly.FromDateTime(contract.CreatedAt.Date).AddDays(-rng.Next(1, 8));
            var quote = NewQuote(contract.Customer!, contract.DepotId, contract.HireStart, contract.ExpectedEnd, created,
                rng.NextDouble() < 0.2 ? QuoteSource.Portal : QuoteSource.Counter, QuoteStatus.Converted);
            quote.ContractId = contract.Id;
            quote.SiteAddress = contract.SiteAddress;
            foreach (var line in contract.Lines)
            {
                quote.Lines.Add(PricedLine(line.Model!, line.Quantity, line.WeekRate, contract.HireStart, contract.ExpectedEnd));
            }

            quotes.Add(quote);
        }

        // Open and lost quotes.
        var plan = new (QuoteStatus Status, int Count, int CreatedFrom, int CreatedTo, int StartFrom, int StartTo)[]
        {
            (QuoteStatus.Requested, 5, -3, 0, 2, 20),
            (QuoteStatus.Draft, 3, -4, -1, 3, 25),
            (QuoteStatus.Sent, 7, -10, -1, 1, 30),
            (QuoteStatus.Accepted, 4, -8, -2, 1, 14),
            (QuoteStatus.Declined, 4, -60, -10, -50, -5),
            (QuoteStatus.Expired, 5, -70, -16, -55, -2),
        };
        var open = customers.Where(c => !c.OnStop).ToList();
        foreach (var (status, count, createdFrom, createdTo, startFrom, startTo) in plan)
        {
            for (var i = 0; i < count; i++)
            {
                var customer = open[rng.Next(open.Count)];
                var start = today.AddDays(rng.Next(startFrom, startTo + 1));
                var end = start.AddDays(HireLengths[rng.Next(HireLengths.Length)] - 1);
                var source = status == QuoteStatus.Requested ? QuoteSource.Portal : (rng.NextDouble() < 0.3 ? QuoteSource.Phone : QuoteSource.Counter);
                var quote = NewQuote(customer, customer.HomeDepotId ?? depots[0].Id, start, end, today.AddDays(rng.Next(createdFrom, createdTo + 1)), source, status);
                quote.SiteAddress = SiteFor(customer);
                var lineCount = rng.Next(1, 4);
                foreach (var model in models.OrderBy(_ => rng.Next()).Take(lineCount))
                {
                    quote.Lines.Add(PricedLine(model, model.IsSerialised ? rng.Next(1, 3) : rng.Next(4, 20) * 5, Discount(model.WeekRate, customer), start, end));
                }

                if (status == QuoteStatus.Requested)
                {
                    quote.Notes = PortalNotes[rng.Next(PortalNotes.Length)];
                }

                quotes.Add(quote);
            }
        }

        foreach (var quote in quotes.OrderBy(q => q.CreatedAt))
        {
            quote.Number = $"Q-{await NextAsync("QuoteNumbers", ct):000000}";
        }

        db.Quotes.AddRange(quotes);
        await db.SaveChangesAsync(ct);

        foreach (var quote in quotes.Where(q => q.ContractId is not null))
        {
            contracts.Single(c => c.Id == quote.ContractId).QuoteId = quote.Id;
        }

        await db.SaveChangesAsync(ct);
    }

    private static readonly string[] PortalNotes =
    [
        "Need it delivered before 8am please, site opens at 7:30.",
        "Can you include a breaker attachment if available?",
        "Narrow side access, about 900 mm. Please confirm it fits.",
        "Collection from your depot, we have our own trailer.",
        "Weekend working, can we collect Friday afternoon?",
    ];

    private Quote NewQuote(Customer customer, int depotId, DateOnly start, DateOnly end, DateOnly created, QuoteSource source, QuoteStatus status)
    {
        var depot = depotCodes[depotId];
        return new Quote
        {
            CustomerId = customer.Id,
            DepotId = depotId,
            Status = status,
            Source = source,
            HireStart = start,
            HireEnd = end,
            ValidUntil = status == QuoteStatus.Expired ? created.AddDays(14) : created.AddDays(14 + rng.Next(0, 8)),
            CustomerReference = rng.NextDouble() < 0.4 ? $"REF {rng.Next(1000, 9999)}" : null,
            CreatedAt = Booked(created, rng.Next(8, 18)),
            CreatedBy = source == QuoteSource.Portal ? customer.ContactName : Staff(depot),
        };
    }

    private static QuoteLine PricedLine(EquipmentModel model, int quantity, decimal weekRate, DateOnly start, DateOnly end) => new()
    {
        ModelId = model.Id,
        Model = model,
        Quantity = quantity,
        DayRate = model.DayRate,
        WeekRate = weekRate,
        LineTotal = HireCharge.ForPeriod(model.DayRate, weekRate, start, end, quantity),
    };

    private async Task SeedBillingAsync(List<Contract> contracts, CancellationToken ct)
    {
        // Invoice monthly, as the firm does, on the first of each month for the month before: through the real
        // stored procedure, with "today" set to the run date.
        var monthEnds = Enumerable.Range(1, 4)
            .Select(i => new DateOnly(today.Year, today.Month, 1).AddMonths(-i + 1).AddDays(-1))
            .Where(d => d < today)
            .OrderBy(d => d)
            .ToList();

        var charges = contracts.SelectMany(c => c.Lines).SelectMany(l => l.DamageCharges.Select(d => (Charge: d, l.ReturnedOn))).ToList();
        foreach (var (charge, _) in charges)
        {
            charge.Status = ChargeStatus.Waived; // parked until their month comes round
        }

        await db.SaveChangesAsync(ct);

        foreach (var monthEnd in monthEnds)
        {
            foreach (var (charge, returnedOn) in charges.Where(c => c.ReturnedOn <= monthEnd && c.Charge.Status == ChargeStatus.Waived))
            {
                charge.Status = ChargeStatus.Raised;
            }

            await db.SaveChangesAsync(ct);
            var runDate = monthEnd.AddDays(1);
            var manager = DemoPeople.Users.First(u => u.Role == Roles.DepotManager).Name;
            var result = await procedures.QuerySingleAsync<InvoiceRunResult>("hire.usp_RunInvoicing", new
            {
                PeriodTo = monthEnd,
                Today = runDate,
                RunBy = manager,
                VatRatePercent = 20m,
                PaymentTermsDays = 30,
            }, ct);

            await db.InvoiceRuns.Where(r => r.Id == result.RunId).ExecuteUpdateAsync(s => s
                .SetProperty(r => r.StartedAt, At(runDate, 6))
                .SetProperty(r => r.CompletedAt, At(runDate, 6).AddSeconds(rng.Next(2, 9))), ct);
            await db.AuditLog.Where(a => a.EntityType == "InvoiceRun" && a.EntityId == result.RunId.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.At, At(runDate, 6).AddSeconds(10)), ct);
        }

        foreach (var (charge, _) in charges.Where(c => c.Charge.Status == ChargeStatus.Waived))
        {
            charge.Status = ChargeStatus.Raised; // raised since the last run: waiting for the next one
        }

        await db.SaveChangesAsync(ct);

        // A few credit notes, through the real procedure.
        var invoices = await db.Invoices.OrderBy(i => i.Id).ToListAsync(ct);
        var reasons = new[]
        {
            "Machine broke down on site; two days off-hire agreed with the customer.",
            "Delivery charge applied twice in error.",
            "Goodwill: hire extended while our engineer attended.",
        };
        for (var i = 0; i < Math.Min(3, invoices.Count); i++)
        {
            var invoice = invoices[(i * 7 + 3) % invoices.Count];
            var net = Math.Round(invoice.Net * (i == 1 ? 1m : 0.25m), 2);
            var result = await procedures.QuerySingleAsync<CreditNoteResult>("hire.usp_IssueCreditNote", new
            {
                InvoiceId = invoice.Id,
                Net = net,
                Reason = reasons[i],
                IssuedBy = DemoPeople.Users.First(u => u.Role == Roles.DepotManager).Name,
            }, ct);
            var issued = At(invoice.IssuedOn.AddDays(rng.Next(3, 12)), 11);
            await db.CreditNotes.Where(c => c.Id == result.CreditNoteId).ExecuteUpdateAsync(s => s.SetProperty(c => c.IssuedAt, issued), ct);
            await db.AuditLog.Where(a => a.Action == "CreditNoteIssued" && a.EntityId == invoice.Id.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.At, issued), ct);
        }

        // Most invoices past their due date have been paid.
        foreach (var invoice in await db.Invoices.Where(i => i.Status == InvoiceStatus.Issued && i.DueOn < today).ToListAsync(ct))
        {
            if (rng.NextDouble() < 0.85)
            {
                invoice.Status = InvoiceStatus.Paid;
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedAuditAsync(List<Contract> contracts, CancellationToken ct)
    {
        foreach (var contract in contracts)
        {
            db.AuditLog.Add(new AuditEntry
            {
                At = contract.CreatedAt,
                Actor = contract.CreatedBy,
                Action = "ContractCreated",
                EntityType = "Contract",
                EntityId = contract.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Summary = $"{contract.Number} for {contract.Customer!.Name}, {contract.Lines.Count} item(s), {contract.HireStart:dd/MM/yyyy} to {contract.ExpectedEnd:dd/MM/yyyy}.",
            });

            foreach (var line in contract.Lines)
            {
                foreach (var movement in line.Movements)
                {
                    var what = line.Asset?.AssetTag ?? $"{line.Quantity} x {line.Model!.Name}";
                    db.AuditLog.Add(new AuditEntry
                    {
                        At = movement.At,
                        Actor = movement.RecordedBy,
                        Action = movement.Type == MovementType.CheckOut ? "CheckedOut" : "CheckedIn",
                        EntityType = "Contract",
                        EntityId = contract.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        Summary = movement.Type == MovementType.CheckOut
                            ? $"{what} out on {contract.Number}, condition {movement.Condition}."
                            : $"{what} back from {contract.Number}, condition {movement.Condition}. {movement.Notes}",
                    });
                }
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedOperationsAsync(CancellationToken ct)
    {
        var admin = DemoPeople.Users.First(u => u.Role == Roles.Administrator).Name;
        var now = clock.GetUtcNow();
        db.Settings.AddRange(
            Setting("Company.Name", CompanyName, "Trading name shown on paperwork and the portal."),
            Setting("Billing.VatRatePercent", "20", "Standard VAT rate applied by the invoicing run."),
            Setting("Billing.PaymentTermsDays", "30", "Days from the invoice date to the due date for credit accounts."),
            Setting("Quotes.ValidityDays", "14", "How long a sent quote stays open."),
            Setting("Portal.RequestsEnabled", "true", "Customers can request quotes from the portal."),
            Setting("Jobs.TimingRetentionDays", "30", "How long stored-procedure timings are kept."),
            Setting("Jobs.OverdueGraceDays", "0", "Days after the expected return before a hire counts as overdue."));

        var jobs = new (string Name, int Hour, int Minute)[]
        {
            ("Quote expiry", 1, 30),
            ("Overdue hire check", 6, 0),
            ("Inspection due list", 6, 5),
            ("Timing retention", 2, 0),
        };
        for (var day = 14; day >= 1; day--)
        {
            foreach (var (name, hour, minute) in jobs)
            {
                var started = At(today.AddDays(-day), hour).AddMinutes(minute);
                var failed = name == "Inspection due list" && day == 5;
                db.JobRuns.Add(new JobRun
                {
                    JobName = name,
                    StartedAt = started,
                    FinishedAt = started.AddMilliseconds(rng.Next(180, 2400)),
                    Succeeded = !failed,
                    ItemsAffected = failed ? 0 : rng.Next(0, 9),
                    Message = failed ? "Execution Timeout Expired after 30 seconds. The run was retried at the next schedule." : null,
                    TriggeredBy = "Schedule",
                });
            }
        }

        db.AuditLog.Add(new AuditEntry
        {
            At = now.AddDays(-12),
            Actor = admin,
            Action = "SettingChanged",
            EntityType = "Setting",
            EntityId = "Quotes.ValidityDays",
            Summary = "Quotes.ValidityDays changed from 10 to 14.",
        });
        await db.SaveChangesAsync(ct);
        LogSeeded(logger);

        SystemSetting Setting(string key, string value, string description) => new()
        {
            Key = key,
            Value = value,
            Description = description,
            UpdatedAt = now.AddDays(-30),
            UpdatedBy = admin,
        };
    }

    private Task<int> NextAsync(string sequence, CancellationToken ct) => Sequences.NextAsync(db, sequence, ct);

    private string Staff(Depot depot) => Staff(depot.Code);

    private string Staff(string depotCode)
    {
        var staff = DemoPeople.StaffAt(depotCode);
        return staff.Count == 0 ? DemoPeople.Users[0].Name : staff[rng.Next(staff.Count)];
    }

    private string SiteFor(Customer customer)
    {
        string[] sites =
        [
            "Plot 14, Aire Valley Business Park",
            "Former mill site, Canal Wharf",
            "St Anne's Primary School (rear car park)",
            "Unit 6, Riverside Trading Estate",
            "Hollins Lane housing scheme, phase 2",
            "Market Street, outside No. 42",
            "Northfield Leisure Centre",
            "Station Approach car park",
        ];
        return $"{sites[rng.Next(sites.Length)]}, {customer.Town}";
    }

    private decimal Discount(decimal weekRate, Customer customer) =>
        customer.AccountType == AccountType.Credit && customer.CreditLimit >= 30000 && rng.NextDouble() < 0.6
            ? Math.Round(weekRate * 0.9m, 2)
            : weekRate;

    private static DateOnly Clamp(DateOnly value, DateOnly min, DateOnly max) =>
        value < min ? min : value > max ? max : value;

    /// <summary>When something was booked: on the day given, but never later than now (future hires were booked in the past).</summary>
    private DateTimeOffset Booked(DateOnly day, int hour)
    {
        var at = At(day, hour);
        // A fixed offset, not the random generator, so the rest of the seeded data stays the same.
        var latest = clock.GetLocalNow().AddMinutes(-(15 + (day.DayNumber * 37 + hour * 11) % 480));
        return at < latest ? at : latest;
    }

    private static DateTimeOffset At(DateOnly day, int hour)
    {
        var local = day.ToDateTime(new TimeOnly(hour, 0));
        return new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeding Kestrelmoor Hire demo data for {Today}")]
    private static partial void LogSeeding(ILogger logger, DateOnly today);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo data seeded")]
    private static partial void LogSeeded(ILogger logger);
}
