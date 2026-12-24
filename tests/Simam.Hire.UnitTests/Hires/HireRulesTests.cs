// Built by Junaid Malik · Simam Digital
using Simam.Hire.Domain.Catalogue;
using Simam.Hire.Domain.Customers;
using Simam.Hire.Domain.Hires;

namespace Simam.Hire.UnitTests.Hires;

public sealed class HireRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);

    private static readonly EquipmentModel Excavator = new() { Id = 7, Code = "EX15", Name = "1.5 t mini excavator", IsSerialised = true };

    private static ContractLine ReservedLine() => new() { Id = 1, ModelId = Excavator.Id, Model = Excavator, Status = ContractLineStatus.Reserved };

    private static Asset Unit(Action<Asset>? change = null)
    {
        var asset = new Asset { Id = 30, AssetTag = "EX-0142", ModelId = Excavator.Id, DepotId = 1, Status = AssetStatus.Available, NextInspectionDue = Today.AddDays(40) };
        change?.Invoke(asset);
        return asset;
    }

    [Fact]
    public void An_available_in_date_unit_at_the_contract_depot_can_go_out() =>
        Should.NotThrow(() => HireRules.EnsureCanCheckOut(ReservedLine(), Unit(), contractDepotId: 1, Today));

    [Fact]
    public void A_serialised_line_needs_a_fleet_number() =>
        Should.Throw<HireRuleException>(() => HireRules.EnsureCanCheckOut(ReservedLine(), null, 1, Today)).Message.ShouldContain("fleet number");

    [Fact]
    public void Bulk_lines_go_out_without_a_fleet_number()
    {
        var line = ReservedLine();
        line.Model = new EquipmentModel { Id = 9, IsSerialised = false };
        Should.NotThrow(() => HireRules.EnsureCanCheckOut(line, null, 1, Today));
    }

    [Fact]
    public void A_unit_of_another_model_is_refused() =>
        Should.Throw<HireRuleException>(() => HireRules.EnsureCanCheckOut(ReservedLine(), Unit(a => a.ModelId = 8), 1, Today));

    [Theory]
    [InlineData(AssetStatus.OnHire)]
    [InlineData(AssetStatus.InWorkshop)]
    [InlineData(AssetStatus.Quarantined)]
    [InlineData(AssetStatus.Retired)]
    public void Only_available_units_can_go_out(AssetStatus status) =>
        Should.Throw<HireRuleException>(() => HireRules.EnsureCanCheckOut(ReservedLine(), Unit(a => a.Status = status), 1, Today));

    [Fact]
    public void A_unit_held_at_another_depot_must_be_transferred_first() =>
        Should.Throw<HireRuleException>(() => HireRules.EnsureCanCheckOut(ReservedLine(), Unit(a => a.DepotId = 2), 1, Today)).Message.ShouldContain("another depot");

    [Fact]
    public void A_unit_overdue_its_inspection_is_blocked() =>
        Should.Throw<HireRuleException>(() => HireRules.EnsureCanCheckOut(ReservedLine(), Unit(a => a.NextInspectionDue = Today.AddDays(-1)), 1, Today))
            .Message.ShouldContain("inspection");

    [Fact]
    public void A_unit_due_inspection_today_can_still_go_out() =>
        Should.NotThrow(() => HireRules.EnsureCanCheckOut(ReservedLine(), Unit(a => a.NextInspectionDue = Today), 1, Today));

    [Fact]
    public void A_line_already_out_cannot_be_checked_out_again()
    {
        var line = ReservedLine();
        line.Status = ContractLineStatus.OnHire;
        Should.Throw<HireRuleException>(() => HireRules.EnsureCanCheckOut(line, Unit(), 1, Today));
    }

    [Fact]
    public void Customers_on_stop_cannot_hire()
    {
        var customer = new Customer { Name = "Calder Groundworks Ltd", OnStop = true, OnStopReason = "two invoices over 60 days" };
        Should.Throw<HireRuleException>(() => HireRules.EnsureCanHire(customer)).Message.ShouldContain("two invoices over 60 days");
    }

    [Fact]
    public void Off_hire_cannot_be_before_the_item_went_out()
    {
        var line = new ContractLine { Status = ContractLineStatus.OnHire, OnHireDate = Today.AddDays(-5) };
        Should.Throw<HireRuleException>(() => HireRules.EnsureCanOffHire(line, Today.AddDays(-6)));
        Should.NotThrow(() => HireRules.EnsureCanOffHire(line, Today.AddDays(-5)));
    }

    [Fact]
    public void Off_hire_cannot_be_before_the_date_already_invoiced()
    {
        var line = new ContractLine { Status = ContractLineStatus.OnHire, OnHireDate = Today.AddDays(-40), InvoicedThrough = Today.AddDays(-4) };
        Should.Throw<HireRuleException>(() => HireRules.EnsureCanOffHire(line, Today.AddDays(-10))).Message.ShouldContain("credit note");
    }

    [Theory]
    [InlineData(ContractLineStatus.OnHire, true)]
    [InlineData(ContractLineStatus.OffHired, true)]
    [InlineData(ContractLineStatus.Reserved, false)]
    [InlineData(ContractLineStatus.Returned, false)]
    public void Only_items_that_are_out_can_be_checked_in(ContractLineStatus status, bool allowed)
    {
        var line = new ContractLine { Status = status };
        if (allowed)
        {
            Should.NotThrow(() => HireRules.EnsureCanCheckIn(line));
        }
        else
        {
            Should.Throw<HireRuleException>(() => HireRules.EnsureCanCheckIn(line));
        }
    }

    [Theory]
    [InlineData(new[] { ContractLineStatus.Reserved, ContractLineStatus.Reserved }, ContractStatus.Open)]
    [InlineData(new[] { ContractLineStatus.OnHire, ContractLineStatus.Reserved }, ContractStatus.OnHire)]
    [InlineData(new[] { ContractLineStatus.OnHire, ContractLineStatus.Returned }, ContractStatus.PartReturned)]
    [InlineData(new[] { ContractLineStatus.Returned, ContractLineStatus.Cancelled }, ContractStatus.Closed)]
    [InlineData(new[] { ContractLineStatus.Cancelled }, ContractStatus.Cancelled)]
    public void Contract_status_follows_its_lines(ContractLineStatus[] lines, ContractStatus expected) =>
        HireRules.StatusFromLines(lines.Select(s => new ContractLine { Status = s }).ToList()).ShouldBe(expected);

    [Fact]
    public void A_sent_quote_can_be_accepted_until_it_lapses()
    {
        var quote = new Quote { Status = QuoteStatus.Sent, ValidUntil = Today };
        HireRules.CanAccept(quote, Today).ShouldBeTrue();
        HireRules.CanAccept(quote, Today.AddDays(1)).ShouldBeFalse();
    }

    [Fact]
    public void A_quote_cannot_be_sent_until_every_line_is_priced()
    {
        var quote = new Quote { Status = QuoteStatus.Requested };
        quote.Lines.Add(new QuoteLine { LineTotal = 120m });
        quote.Lines.Add(new QuoteLine { LineTotal = 0m });
        HireRules.CanSend(quote).ShouldBeFalse();
        quote.Lines[1].LineTotal = 45m;
        HireRules.CanSend(quote).ShouldBeTrue();
    }

    [Fact]
    public void An_expired_quote_cannot_become_a_contract()
    {
        var quote = new Quote { Number = "Q-004133", Status = QuoteStatus.Accepted, ValidUntil = Today.AddDays(-1) };
        Should.Throw<HireRuleException>(() => HireRules.EnsureCanConvert(quote, new Customer(), Today)).Message.ShouldContain("expired");
    }
}
