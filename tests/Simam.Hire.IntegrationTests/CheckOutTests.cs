// Built by Junaid Malik · Simam Digital
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Domain.Catalogue;
using Simam.Hire.Domain.Hires;
using Simam.Hire.Domain.Operations;

namespace Simam.Hire.IntegrationTests;

/// <summary>Check-out on the contract screen: the web replacement for the legacy check-out form (docs/migration/check-out.md).</summary>
public sealed class CheckOutTests(HireApp app)
{
    private static Dictionary<string, string> Form(Arrange.Hire hire, int hours = 1200) => new()
    {
        ["LineId"] = hire.LineId.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["AssetId"] = hire.AssetId.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["Condition"] = "A",
        ["HoursMeter"] = hours.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["FuelFull"] = "true",
        ["Notes"] = "Bucket and quick hitch sent",
    };

    [Fact]
    public async Task Checking_out_puts_the_unit_on_hire_from_today()
    {
        var hire = await Arrange.ReservedHireAsync(app);
        using var client = await app.SignedInAsAsync(Roles.Counter);
        var page = await client.FollowAsync(await client.PostFormAsync($"/office/contracts/details/{hire.ContractId}", $"/office/contracts/{hire.ContractId}/check-out", Form(hire)));
        page.ShouldContain("Checked out.");

        var line = await app.WithDbAsync(db => db.ContractLines.Include(l => l.Asset).Include(l => l.Movements).Include(l => l.Contract).SingleAsync(l => l.Id == hire.LineId));
        line.Status.ShouldBe(ContractLineStatus.OnHire);
        line.OnHireDate.ShouldBe(Arrange.Today);
        line.Asset!.Status.ShouldBe(AssetStatus.OnHire);
        line.Contract!.Status.ShouldBe(ContractStatus.OnHire);
        var movement = line.Movements.ShouldHaveSingleItem();
        movement.Type.ShouldBe(MovementType.CheckOut);
        movement.HoursMeter.ShouldBe(1200);
        movement.FuelFull.ShouldBe(true);
        movement.RecordedBy.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task A_unit_overdue_its_inspection_stays_in_the_yard()
    {
        var hire = await Arrange.ReservedHireAsync(app, inspectionDue: Arrange.Today.AddDays(-3));
        using var client = await app.SignedInAsAsync(Roles.Counter);
        var page = await client.FollowAsync(await client.PostFormAsync($"/office/contracts/details/{hire.ContractId}", $"/office/contracts/{hire.ContractId}/check-out", Form(hire)));
        page.ShouldContain($"{hire.AssetTag} is overdue its inspection");
        (await app.WithDbAsync(db => db.ContractLines.Where(l => l.Id == hire.LineId).Select(l => l.Status).SingleAsync())).ShouldBe(ContractLineStatus.Reserved);
    }

    [Fact]
    public async Task Nothing_goes_out_to_a_customer_on_stop()
    {
        var hire = await Arrange.ReservedHireAsync(app);
        using var client = await app.SignedInAsAsync(Roles.Counter);

        // Accounts put the customer on stop while the counter has the contract open.
        var page = await client.FollowAsync(await client.PostFormAsync($"/office/contracts/details/{hire.ContractId}", $"/office/contracts/{hire.ContractId}/check-out", Form(hire),
            () => app.WithDbAsync(db => db.Customers.Where(c => c.Id == hire.CustomerId).ExecuteUpdateAsync(s => s.SetProperty(c => c.OnStop, true)))));
        page.ShouldContain("is on stop");
        page.ShouldNotContain($"action=\"/office/contracts/{hire.ContractId}/check-out\""); // and the form has gone
        (await app.WithDbAsync(db => db.Assets.Where(a => a.Id == hire.AssetId).Select(a => a.Status).SingleAsync())).ShouldBe(AssetStatus.Available);
    }

    [Fact]
    public async Task The_hours_meter_cannot_read_less_than_the_unit_last_showed()
    {
        var hire = await Arrange.ReservedHireAsync(app);
        using var client = await app.SignedInAsAsync(Roles.Counter);
        var page = await client.FollowAsync(await client.PostFormAsync($"/office/contracts/details/{hire.ContractId}", $"/office/contracts/{hire.ContractId}/check-out", Form(hire, hours: 900)));
        page.ShouldContain("cannot go backwards");
    }
}
