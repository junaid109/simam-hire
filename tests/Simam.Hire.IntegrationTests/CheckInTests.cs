// Built by Junaid Malik · Simam Digital
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Domain.Catalogue;
using Simam.Hire.Domain.Hires;
using Simam.Hire.Domain.Operations;

namespace Simam.Hire.IntegrationTests;

/// <summary>Check-in on the contract screen: the web replacement for the legacy check-in form (docs/migration/check-in.md).</summary>
public sealed class CheckInTests(HireApp app)
{
    private static Dictionary<string, string> Form(Arrange.Hire hire, string condition = "B", int hours = 1236, DateOnly? returnedOn = null) => new()
    {
        ["LineId"] = hire.LineId.ToString(CultureInfo.InvariantCulture),
        ["ReturnedOn"] = (returnedOn ?? Arrange.Today).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        ["Condition"] = condition,
        ["HoursMeter"] = hours.ToString(CultureInfo.InvariantCulture),
        ["FuelFull"] = "true",
        ["ToWorkshop"] = "false",
    };

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, Arrange.Hire hire, Dictionary<string, string> form) =>
        client.PostFormAsync($"/office/contracts/details/{hire.ContractId}", $"/office/contracts/{hire.ContractId}/check-in", form);

    [Fact]
    public async Task A_clean_return_goes_back_into_the_hire_fleet()
    {
        var hire = await Arrange.OnHireAsync(app, daysAgo: 5);
        using var client = await app.SignedInAsAsync(Roles.Counter);
        (await client.FollowAsync(await PostAsync(client, hire, Form(hire)))).ShouldContain("Checked in.");

        var line = await app.WithDbAsync(db => db.ContractLines.Include(l => l.Asset).Include(l => l.Contract).SingleAsync(l => l.Id == hire.LineId));
        line.Status.ShouldBe(ContractLineStatus.Returned);
        line.ReturnedOn.ShouldBe(Arrange.Today);
        line.OffHireDate.ShouldBe(Arrange.Today);
        line.Asset!.Status.ShouldBe(AssetStatus.Available);
        line.Asset.HoursMeter.ShouldBe(1236);
        line.Contract!.Status.ShouldBe(ContractStatus.Closed);
    }

    [Fact]
    public async Task Grade_D_quarantines_the_unit()
    {
        var hire = await Arrange.OnHireAsync(app, daysAgo: 3);
        using var client = await app.SignedInAsAsync(Roles.Counter);
        await client.FollowAsync(await PostAsync(client, hire, Form(hire, condition: "D")));
        (await app.WithDbAsync(db => db.Assets.Where(a => a.Id == hire.AssetId).Select(a => a.Status).SingleAsync())).ShouldBe(AssetStatus.Quarantined);
    }

    [Fact]
    public async Task Send_to_workshop_keeps_the_unit_off_the_available_list()
    {
        var hire = await Arrange.OnHireAsync(app, daysAgo: 3);
        using var client = await app.SignedInAsAsync(Roles.Counter);
        var form = Form(hire, condition: "C");
        form["ToWorkshop"] = "true";
        form["FuelFull"] = "false";
        await client.FollowAsync(await PostAsync(client, hire, form));
        (await app.WithDbAsync(db => db.Assets.Where(a => a.Id == hire.AssetId).Select(a => a.Status).SingleAsync())).ShouldBe(AssetStatus.InWorkshop);
        (await app.WithDbAsync(db => db.ContractLines.Where(l => l.Id == hire.LineId).SelectMany(l => l.Movements).Where(m => m.Type == MovementType.CheckIn).Select(m => m.FuelFull).SingleAsync())).ShouldBe(false);
    }

    [Fact]
    public async Task A_damage_charge_is_raised_for_the_next_invoice()
    {
        var hire = await Arrange.OnHireAsync(app, daysAgo: 8);
        using var client = await app.SignedInAsAsync(Roles.Counter);
        var form = Form(hire);
        form["ChargeDescription"] = "Replacement bucket tooth";
        form["ChargeAmount"] = "86.40";
        (await client.FollowAsync(await PostAsync(client, hire, form))).ShouldContain("The charge goes on the next invoice.");
        var charge = await app.WithDbAsync(db => db.DamageCharges.SingleAsync(c => c.ContractLineId == hire.LineId));
        charge.Amount.ShouldBe(86.40m);
        charge.Status.ShouldBe(ChargeStatus.Raised);

        // A manager can waive it from the same page.
        using var manager = await app.SignedInAsAsync(Roles.DepotManager);
        await manager.FollowAsync(await manager.PostFormAsync($"/office/contracts/details/{hire.ContractId}", $"/office/contracts/{hire.ContractId}/charges/{charge.Id}/waive", []));
        (await app.WithDbAsync(db => db.DamageCharges.Where(c => c.Id == charge.Id).Select(c => c.Status).SingleAsync())).ShouldBe(ChargeStatus.Waived);
    }

    [Fact]
    public async Task A_late_booking_in_can_be_back_dated_but_not_before_it_went_out()
    {
        var hire = await Arrange.OnHireAsync(app, daysAgo: 6);
        using var client = await app.SignedInAsAsync(Roles.Counter);
        (await client.FollowAsync(await PostAsync(client, hire, Form(hire, returnedOn: Arrange.Today.AddDays(-7))))).ShouldContain("cannot be before the item went out");

        await client.FollowAsync(await PostAsync(client, hire, Form(hire, returnedOn: Arrange.Today.AddDays(-2))));
        (await app.WithDbAsync(db => db.ContractLines.Where(l => l.Id == hire.LineId).Select(l => l.ReturnedOn).SingleAsync())).ShouldBe(Arrange.Today.AddDays(-2));
    }

    [Fact]
    public async Task The_hours_meter_cannot_go_backwards()
    {
        var hire = await Arrange.OnHireAsync(app, daysAgo: 2);
        using var client = await app.SignedInAsAsync(Roles.Counter);
        (await client.FollowAsync(await PostAsync(client, hire, Form(hire, hours: 1100)))).ShouldContain("cannot go backwards");
        (await app.WithDbAsync(db => db.ContractLines.Where(l => l.Id == hire.LineId).Select(l => l.Status).SingleAsync())).ShouldBe(ContractLineStatus.OnHire);
    }
}
