// Built by Junaid Malik · Simam Digital
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Simam.Hire.Data.Procedures;
using Simam.Hire.Domain.Hires;
using Simam.Hire.Domain.Pricing;

namespace Simam.Hire.IntegrationTests;

/// <summary>The T-SQL side: the charge function agrees with C#, and the procedures do what the screens rely on.</summary>
public sealed class ProcedureTests(HireApp app)
{
    public static TheoryData<int> Days => [.. Enumerable.Range(0, 30), 45, 60, 91, 365];

    [Theory]
    [MemberData(nameof(Days))]
    public async Task The_sql_charge_function_matches_the_csharp_pricing_rules(int days)
    {
        app.RequireDatabase();
        await using var connection = new SqlConnection(app.ConnectionString);
        foreach (var (day, week) in new[] { (40m, 150m), (12.50m, 45m), (95m, 285m), (7.35m, 22.05m) })
        {
            var sql = await connection.QuerySingleAsync<decimal>("SELECT Charge FROM hire.itvf_HireCharge(@day, @week, @days)", new { day, week, days });
            sql.ShouldBe(HireCharge.ForDays(day, week, days), $"day {day}, week {week}, {days} days");
        }
    }

    [Fact]
    public async Task A_reservation_takes_a_unit_out_of_availability_for_its_dates()
    {
        var hire = await Arrange.ReservedHireAsync(app);
        // Other tests add units of the same model in parallel, so this checks only what the reservation itself does.
        var during = await app.WithDbAsync(async db =>
        {
            var depotId = await db.Contracts.Where(c => c.Id == hire.ContractId).Select(c => c.DepotId).SingleAsync();
            await using var scope = app.Services.CreateAsyncScope();
            var procedures = scope.ServiceProvider.GetRequiredService<IHireProcedures>();
            return (await procedures.GetAvailabilityAsync(new AvailabilityQuery(Arrange.Today, Arrange.Today.AddDays(6), hire.ModelId, DepotId: depotId), CancellationToken.None)).Single();
        });

        during.PeakCommitted.ShouldBeGreaterThanOrEqualTo(1);
        during.Available.ShouldBeLessThanOrEqualTo(during.Fleet - during.OutOfService - 1);
    }

    [Fact]
    public async Task The_invoicing_run_bills_hire_at_the_same_price_as_the_csharp_rules()
    {
        var hire = await Arrange.OnHireAsync(app, daysAgo: 10);
        await using var scope = app.Services.CreateAsyncScope();
        var procedures = scope.ServiceProvider.GetRequiredService<IHireProcedures>();
        var periodTo = Arrange.Today.AddDays(-1);
        await procedures.RunInvoicingAsync(periodTo, "Integration test", 20m, 30, TestContext.Current.CancellationToken);

        var (line, invoice) = await app.WithDbAsync(async db =>
        {
            var l = await db.ContractLines.AsNoTracking().SingleAsync(x => x.Id == hire.LineId);
            var i = await db.Invoices.AsNoTracking().Include(x => x.Lines).SingleAsync(x => x.ContractId == hire.ContractId);
            return (l, i);
        });

        var expected = HireCharge.ForPeriod(line.DayRate, line.WeekRate, Arrange.Today.AddDays(-10), periodTo);
        invoice.Net.ShouldBe(expected);
        invoice.Vat.ShouldBe(HireCharge.Vat(expected, 20m));
        invoice.Gross.ShouldBe(invoice.Net + invoice.Vat);
        invoice.Lines.ShouldHaveSingleItem().ChargeableDays.ShouldBe(10);
        line.InvoicedThrough.ShouldBe(periodTo);
        line.Status.ShouldBe(ContractLineStatus.OnHire);
    }

    [Fact]
    public async Task A_credit_note_cannot_exceed_what_is_left_on_the_invoice()
    {
        var hire = await Arrange.OnHireAsync(app, daysAgo: 4);
        await using var scope = app.Services.CreateAsyncScope();
        var procedures = scope.ServiceProvider.GetRequiredService<IHireProcedures>();
        await procedures.RunInvoicingAsync(Arrange.Today.AddDays(-1), "Integration test", 20m, 30, TestContext.Current.CancellationToken);
        var invoice = await app.WithDbAsync(db => db.Invoices.AsNoTracking().SingleAsync(i => i.ContractId == hire.ContractId));

        var credit = await procedures.IssueCreditNoteAsync(invoice.Id, 10m, "Breakdown on site, half a day lost", "Integration test", TestContext.Current.CancellationToken);
        credit.Gross.ShouldBe(10m + HireCharge.Vat(10m, 20m));

        await Should.ThrowAsync<HireRuleException>(() =>
            procedures.IssueCreditNoteAsync(invoice.Id, invoice.Net, "More than is left", "Integration test", TestContext.Current.CancellationToken));
    }
}
