// Built by Junaid Malik · Simam Digital
using System.ComponentModel.DataAnnotations;
using Simam.Hire.Domain.Hires;
using Simam.Hire.Web.Features.Catalogue;

namespace Simam.Hire.Web.Features.Quotes;

/// <summary>One requested or quoted item.</summary>
public sealed class QuoteLineInput
{
    [Display(Name = "Item")]
    public int? ModelId { get; set; }

    [Range(1, 999, ErrorMessage = "Quantity must be between 1 and 999.")]
    public int Quantity { get; set; } = 1;

    /// <summary>Counter only: an agreed week rate. Blank uses the list rate.</summary>
    [Range(0, 100000, ErrorMessage = "Enter a week rate of £0 or more.")]
    [Display(Name = "Week rate")]
    public decimal? WeekRate { get; set; }
}

/// <summary>Shared date and line rules for quote forms.</summary>
public abstract class QuoteFormBase : IValidatableObject
{
    [Required(ErrorMessage = "Choose the depot.")]
    [Display(Name = "Depot")]
    public int? DepotId { get; set; }

    [Required(ErrorMessage = "Enter the hire start date.")]
    [DataType(DataType.Date)]
    [Display(Name = "Hire start")]
    public DateOnly? HireStart { get; set; }

    [Required(ErrorMessage = "Enter the expected return date.")]
    [DataType(DataType.Date)]
    [Display(Name = "Expected return")]
    public DateOnly? HireEnd { get; set; }

    [StringLength(300)]
    [Display(Name = "Site address")]
    public string? SiteAddress { get; set; }

    [StringLength(2000)]
    public string? Notes { get; set; }

    public List<QuoteLineInput> Lines { get; set; } = [];

    /// <summary>Lines with an item chosen.</summary>
    public IReadOnlyList<QuoteLineInput> ChosenLines => Lines.Where(l => l.ModelId is not null).ToList();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (HireStart is { } start && HireEnd is { } end && end < start)
        {
            yield return new ValidationResult("The return date must be on or after the hire start.", [nameof(HireEnd)]);
        }

        if (ChosenLines.Count == 0)
        {
            yield return new ValidationResult("Add at least one item.", [nameof(Lines)]);
        }

        if (ChosenLines.GroupBy(l => l.ModelId).Any(g => g.Count() > 1))
        {
            yield return new ValidationResult("Each item can only appear once; change the quantity instead.", [nameof(Lines)]);
        }
    }

    public void PadLines(int rows)
    {
        while (Lines.Count < rows)
        {
            Lines.Add(new QuoteLineInput());
        }
    }
}

/// <summary>A customer asking for a quote on the portal.</summary>
public sealed class QuoteRequestForm : QuoteFormBase
{
    [StringLength(60)]
    [Display(Name = "Your reference (optional)")]
    public string? CustomerReference { get; set; }
}

/// <summary>The counter raising or re-pricing a quote.</summary>
public sealed class QuoteForm : QuoteFormBase
{
    [Required(ErrorMessage = "Choose the customer.")]
    [Display(Name = "Customer")]
    public int? CustomerId { get; set; }

    [StringLength(60)]
    [Display(Name = "Customer reference")]
    public string? CustomerReference { get; set; }

    public QuoteSource Source { get; set; } = QuoteSource.Counter;
}

public sealed record CustomerOption(int Id, string AccountNumber, string Name, bool OnStop);

public sealed class QuoteFormPage<TForm>
    where TForm : QuoteFormBase
{
    public required TForm Form { get; init; }

    public required IReadOnlyList<DepotOption> Depots { get; init; }

    public required IReadOnlyList<ModelCard> Models { get; init; }

    public IReadOnlyList<CustomerOption> Customers { get; init; } = [];

    public int? QuoteId { get; init; }

    public string? QuoteNumber { get; init; }
}

public sealed record QuoteListItem(
    int Id,
    string Number,
    string CustomerName,
    string DepotCode,
    QuoteStatus Status,
    QuoteSource Source,
    DateOnly HireStart,
    DateOnly HireEnd,
    DateOnly ValidUntil,
    decimal NetTotal,
    DateTimeOffset CreatedAt);

public sealed class QuoteListViewModel
{
    public required IReadOnlyList<QuoteListItem> Quotes { get; init; }

    public QuoteStatus? Status { get; init; }

    public required IReadOnlyDictionary<QuoteStatus, int> Counts { get; init; }
}

public sealed class QuoteDetailsViewModel
{
    public required Quote Quote { get; init; }

    public required decimal Vat { get; init; }

    public required decimal VatRatePercent { get; init; }

    public string? ContractNumber { get; init; }

    public required DateOnly Today { get; init; }

    public bool CanEdit => HireRules.CanPrice(Quote);

    public bool CanSend => HireRules.CanSend(Quote);

    public bool CanAccept => HireRules.CanAccept(Quote, Today);

    public bool CanConvert => HireRules.CanConvert(Quote) && Today <= Quote.ValidUntil;

    public bool CanDecline => Quote.Status is QuoteStatus.Requested or QuoteStatus.Draft or QuoteStatus.Sent or QuoteStatus.Accepted;
}
