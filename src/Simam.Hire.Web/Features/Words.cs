// Built by Junaid Malik · Simam Digital
using Simam.Hire.Domain.Billing;
using Simam.Hire.Domain.Catalogue;
using Simam.Hire.Domain.Hires;

namespace Simam.Hire.Web.Features;

/// <summary>
/// Status words for the UI. States are shown in grey with words; only alarms get colour
/// (see <c>docs/design.md</c>, "Grey with words").
/// </summary>
public static class Words
{
    public static string Of(QuoteStatus status) => status switch
    {
        QuoteStatus.Requested => "requested",
        QuoteStatus.Draft => "draft",
        QuoteStatus.Sent => "sent",
        QuoteStatus.Accepted => "accepted",
        QuoteStatus.Declined => "declined",
        QuoteStatus.Expired => "expired",
        QuoteStatus.Converted => "converted to contract",
        _ => status.ToString(),
    };

    public static string Of(ContractStatus status) => status switch
    {
        ContractStatus.Open => "booked",
        ContractStatus.OnHire => "on hire",
        ContractStatus.PartReturned => "part returned",
        ContractStatus.Closed => "closed",
        ContractStatus.Cancelled => "cancelled",
        _ => status.ToString(),
    };

    public static string Of(ContractLineStatus status) => status switch
    {
        ContractLineStatus.Reserved => "reserved",
        ContractLineStatus.OnHire => "on hire",
        ContractLineStatus.OffHired => "off hire, awaiting collection",
        ContractLineStatus.Returned => "returned",
        ContractLineStatus.Cancelled => "cancelled",
        _ => status.ToString(),
    };

    public static string Of(AssetStatus status) => HireRules.Describe(status);

    public static string Of(InvoiceStatus status) => status switch
    {
        InvoiceStatus.Issued => "issued",
        InvoiceStatus.PartCredited => "part credited",
        InvoiceStatus.Credited => "credited",
        InvoiceStatus.Paid => "paid",
        _ => status.ToString(),
    };

    public static string Of(QuoteSource source) => source switch
    {
        QuoteSource.Portal => "portal",
        QuoteSource.Phone => "phone",
        _ => "counter",
    };

    public static string Of(ConditionGrade grade) => grade switch
    {
        ConditionGrade.A => "A, as new",
        ConditionGrade.B => "B, normal wear",
        ConditionGrade.C => "C, damaged but working",
        ConditionGrade.D => "D, not fit for hire",
        _ => grade.ToString(),
    };

    public static string Sentence(string words) => words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];

    public static string Plural(int count, string one, string many) => count == 1 ? $"1 {one}" : $"{count:N0} {many}";
}
