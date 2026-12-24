// Built by Junaid Malik · Simam Digital
using Simam.Hire.Domain.Pricing;

namespace Simam.Hire.UnitTests.Pricing;

public sealed class HireChargeTests
{
    private static readonly DateOnly Monday = new(2026, 11, 2);

    [Fact]
    public void Chargeable_days_count_the_first_and_last_day()
    {
        HireCharge.ChargeableDays(Monday, Monday).ShouldBe(1);
        HireCharge.ChargeableDays(Monday, Monday.AddDays(6)).ShouldBe(7);
    }

    [Fact]
    public void Chargeable_days_are_zero_when_the_end_is_before_the_start() =>
        HireCharge.ChargeableDays(Monday, Monday.AddDays(-1)).ShouldBe(0);

    [Theory]
    [InlineData(1, 40.00)]   // one day
    [InlineData(3, 120.00)]  // three days at the day rate
    [InlineData(4, 150.00)]  // 4 x 40 = 160, capped at one week
    [InlineData(6, 150.00)]  // still capped
    [InlineData(7, 150.00)]  // exactly a week
    [InlineData(8, 190.00)]  // a week and a day
    [InlineData(12, 300.00)] // a week, then 5 odd days capped at a week
    [InlineData(14, 300.00)] // two weeks
    [InlineData(0, 0.00)]
    public void Odd_days_are_charged_daily_but_never_more_than_a_week(int days, double expected) =>
        HireCharge.ForDays(40m, 150m, days).ShouldBe((decimal)expected);

    [Fact]
    public void A_period_multiplies_by_quantity() =>
        HireCharge.ForPeriod(12.50m, 45m, Monday, Monday.AddDays(9), quantity: 20).ShouldBe(20 * (45m + 3 * 12.50m));

    [Fact]
    public void Quantity_must_be_positive() =>
        Should.Throw<ArgumentOutOfRangeException>(() => HireCharge.ForPeriod(10m, 30m, Monday, Monday, quantity: 0));

    [Fact]
    public void Negative_rates_are_rejected() =>
        Should.Throw<ArgumentOutOfRangeException>(() => HireCharge.ForDays(-1m, 30m, 3));

    [Theory]
    [InlineData(100.00, 20, 20.00)]
    [InlineData(0.125, 20, 0.03)]   // 0.025 rounds half away from zero
    [InlineData(12.34, 20, 2.47)]   // 2.468
    [InlineData(1234.56, 17.5, 216.05)] // 216.048
    public void Vat_is_rounded_half_away_from_zero(double net, double rate, double expected) =>
        HireCharge.Vat((decimal)net, (decimal)rate).ShouldBe((decimal)expected);

    [Fact]
    public void Ranges_that_share_a_day_overlap()
    {
        HireCharge.Overlaps(Monday, Monday.AddDays(2), Monday.AddDays(2), Monday.AddDays(5)).ShouldBeTrue();
        HireCharge.Overlaps(Monday, Monday.AddDays(2), Monday.AddDays(3), Monday.AddDays(5)).ShouldBeFalse();
    }
}
