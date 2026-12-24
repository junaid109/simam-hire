// Built by Junaid Malik · Simam Digital
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Domain.Catalogue;
using Simam.Hire.Domain.Customers;
using Simam.Hire.Domain.Hires;

namespace Simam.Hire.IntegrationTests;

/// <summary>
/// Builds the data a test needs on top of the seeded demo data. Every test makes its own customer, units and
/// contract, so tests can run side by side without stepping on each other or on the demo data.
/// </summary>
public static class Arrange
{
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    private static string Unique(string prefix, int length) => (prefix + Guid.NewGuid().ToString("N").ToUpperInvariant())[..length];

    public sealed record Hire(int ContractId, int LineId, int CustomerId, int AssetId, int ModelId, string AssetTag);

    /// <summary>A new customer, a new unit of a serialised model at the Leeds depot, and a contract reserving it.</summary>
    public static Task<Hire> ReservedHireAsync(HireApp app, bool customerOnStop = false, DateOnly? inspectionDue = null) =>
        HireAsync(app, onHireDaysAgo: null, customerOnStop, inspectionDue);

    /// <summary>As <see cref="ReservedHireAsync"/>, but already checked out some days ago with the meter at 1,200 hours.</summary>
    public static Task<Hire> OnHireAsync(HireApp app, int daysAgo) => HireAsync(app, daysAgo, false, null);

    private static async Task<Hire> HireAsync(HireApp app, int? onHireDaysAgo, bool customerOnStop, DateOnly? inspectionDue) =>
        await app.WithDbAsync(async db =>
        {
            var depot = await db.Depots.SingleAsync(d => d.Code == "LDS");
            var model = await db.Models.Where(m => m.IsSerialised && m.IsActive).OrderBy(m => m.Id).FirstAsync();
            var customer = new Customer
            {
                AccountNumber = Unique("T", 8),
                Name = $"Test Plant Users {Unique("", 4)} Ltd",
                AccountType = AccountType.Credit,
                ContactName = "Test Contact",
                Email = "test@plant-users.example",
                Phone = "0113 496 0999",
                AddressLine1 = "1 Test Yard",
                Town = "Leeds",
                Postcode = "LS10 1AA",
                CreditLimit = 5000m,
                OnStop = customerOnStop,
                OnStopReason = customerOnStop ? "Test stop: invoices over 60 days" : null,
                CreatedAt = DateTimeOffset.UtcNow,
            };
            var onHire = onHireDaysAgo is { } d ? Today.AddDays(-d) : (DateOnly?)null;
            var asset = new Asset
            {
                ModelId = model.Id,
                DepotId = depot.Id,
                AssetTag = Unique("TT-", 10),
                SerialNumber = Unique("SN", 12),
                Status = onHire is null ? AssetStatus.Available : AssetStatus.OnHire,
                HoursMeter = 1200,
                LastInspection = Today.AddMonths(-3),
                NextInspectionDue = inspectionDue ?? Today.AddMonths(3),
                PurchasedOn = Today.AddYears(-2),
            };
            var contract = new Contract
            {
                Number = Unique("HC-T", 12),
                Customer = customer,
                DepotId = depot.Id,
                Status = onHire is null ? ContractStatus.Open : ContractStatus.OnHire,
                HireStart = onHire ?? Today,
                ExpectedEnd = (onHire ?? Today).AddDays(6),
                SiteAddress = "Test site, Hunslet Road, Leeds",
                CreatedAt = DateTimeOffset.UtcNow,
                CreatedBy = "Test arrange",
            };
            var line = new ContractLine
            {
                ModelId = model.Id,
                Asset = onHire is null ? null : asset,
                Quantity = 1,
                DayRate = model.DayRate,
                WeekRate = model.WeekRate,
                Status = onHire is null ? ContractLineStatus.Reserved : ContractLineStatus.OnHire,
                OnHireDate = onHire,
            };
            if (onHire is not null)
            {
                line.Movements.Add(new AssetMovement
                {
                    Type = MovementType.CheckOut,
                    At = DateTimeOffset.UtcNow.AddDays(-onHireDaysAgo!.Value),
                    RecordedBy = "Test arrange",
                    Condition = ConditionGrade.A,
                    HoursMeter = 1200,
                    FuelFull = true,
                });
            }

            contract.Lines.Add(line);
            db.Assets.Add(asset);
            db.Contracts.Add(contract);
            await db.SaveChangesAsync();
            return new Hire(contract.Id, line.Id, customer.Id, asset.Id, model.Id, asset.AssetTag);
        });
}
