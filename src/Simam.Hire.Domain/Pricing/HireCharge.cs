// Built by Junaid Malik · Simam Digital
namespace Simam.Hire.Domain.Pricing;

/// <summary>
/// The hire charging rules. These are the same rules the invoicing run applies in T-SQL
/// (<c>hire.itvf_HireCharge</c>); <c>InvoicingParityTests</c> checks the two agree.
/// <list type="bullet">
/// <item>A hire is charged per calendar day, counting the first and the last day (minimum one day).</item>
/// <item>Each full seven days is charged at the week rate.</item>
/// <item>Left-over days are charged at the day rate, but never more than one week rate (a weekly cap).</item>
/// <item>VAT is worked out on the invoice total, rounded half away from zero to the penny.</item>
/// </list>
/// </summary>
public static class HireCharge
{
    public const int DaysPerWeek = 7;

    /// <summary>Chargeable days from <paramref name="from"/> to <paramref name="to"/>, both included.</summary>
    public static int ChargeableDays(DateOnly from, DateOnly to)
    {
        if (to < from)
        {
            return 0;
        }

        return to.DayNumber - from.DayNumber + 1;
    }

    /// <summary>Hire charge for one unit for a number of days.</summary>
    public static decimal ForDays(decimal dayRate, decimal weekRate, int days)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dayRate);
        ArgumentOutOfRangeException.ThrowIfNegative(weekRate);
        if (days <= 0)
        {
            return 0m;
        }

        var weeks = days / DaysPerWeek;
        var oddDays = days % DaysPerWeek;
        var oddCharge = Math.Min(oddDays * dayRate, weekRate);
        return (weeks * weekRate) + oddCharge;
    }

    /// <summary>Hire charge for a quantity of units over a period.</summary>
    public static decimal ForPeriod(decimal dayRate, decimal weekRate, DateOnly from, DateOnly to, int quantity = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        return ForDays(dayRate, weekRate, ChargeableDays(from, to)) * quantity;
    }

    /// <summary>VAT on a net amount at a percentage rate, rounded to the penny.</summary>
    public static decimal Vat(decimal net, decimal ratePercent) =>
        Math.Round(net * ratePercent / 100m, 2, MidpointRounding.AwayFromZero);

    /// <summary>Whether two inclusive date ranges share at least one day.</summary>
    public static bool Overlaps(DateOnly aFrom, DateOnly aTo, DateOnly bFrom, DateOnly bTo) =>
        aFrom <= bTo && bFrom <= aTo;
}
