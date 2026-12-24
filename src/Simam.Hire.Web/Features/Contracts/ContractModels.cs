// Built by Junaid Malik · Simam Digital
using System.ComponentModel.DataAnnotations;
using Simam.Hire.Domain.Billing;
using Simam.Hire.Domain.Catalogue;
using Simam.Hire.Domain.Hires;

namespace Simam.Hire.Web.Features.Contracts;

public sealed class CheckOutForm
{
    [Required]
    public int LineId { get; set; }

    [Display(Name = "Fleet number")]
    public int? AssetId { get; set; }

    [Display(Name = "Condition")]
    public ConditionGrade Condition { get; set; } = ConditionGrade.A;

    [Range(0, 999999, ErrorMessage = "Enter the hours shown on the meter.")]
    [Display(Name = "Hours meter")]
    public int? HoursMeter { get; set; }

    [Display(Name = "Fuel full")]
    public bool FuelFull { get; set; } = true;

    [StringLength(1000)]
    [Display(Name = "Condition notes")]
    public string? Notes { get; set; }
}

public sealed class CheckInForm
{
    [Required]
    public int LineId { get; set; }

    /// <summary>Defaults to today. Can be back-dated (a late booking-in), never before the on-hire date or in the future.</summary>
    [DataType(DataType.Date)]
    [Display(Name = "Returned on")]
    public DateOnly? ReturnedOn { get; set; }

    [Display(Name = "Condition")]
    public ConditionGrade Condition { get; set; } = ConditionGrade.B;

    [Range(0, 999999, ErrorMessage = "Enter the hours shown on the meter.")]
    [Display(Name = "Hours meter")]
    public int? HoursMeter { get; set; }

    [Display(Name = "Fuel full")]
    public bool FuelFull { get; set; } = true;

    [StringLength(1000)]
    [Display(Name = "Condition notes")]
    public string? Notes { get; set; }

    [StringLength(200)]
    [Display(Name = "Charge for")]
    public string? ChargeDescription { get; set; }

    [Range(0, 100000, ErrorMessage = "Enter a charge of £0 or more.")]
    [Display(Name = "Charge (£, ex VAT)")]
    public decimal? ChargeAmount { get; set; }

    /// <summary>Send the unit to the workshop instead of back to the hire fleet.</summary>
    [Display(Name = "Send to workshop")]
    public bool ToWorkshop { get; set; }
}

public sealed class OffHireForm
{
    [Required]
    public int LineId { get; set; }

    [Required(ErrorMessage = "Enter the off-hire date.")]
    [DataType(DataType.Date)]
    [Display(Name = "Off-hire date")]
    public DateOnly? OffHireDate { get; set; }

    [StringLength(100)]
    [Display(Name = "Off-hire reference")]
    public string? Reference { get; set; }
}

/// <summary>The counter booking a hire directly, without a quote.</summary>
public sealed class NewContractForm : IValidatableObject
{
    [Required(ErrorMessage = "Choose the customer.")]
    [Display(Name = "Customer")]
    public int? CustomerId { get; set; }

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
    public DateOnly? ExpectedEnd { get; set; }

    [Required(ErrorMessage = "Enter the site address.")]
    [StringLength(300)]
    [Display(Name = "Site address")]
    public string? SiteAddress { get; set; }

    [StringLength(40)]
    [Display(Name = "Purchase order")]
    public string? PurchaseOrder { get; set; }

    public List<Quotes.QuoteLineInput> Lines { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (HireStart is { } s && ExpectedEnd is { } e && e < s)
        {
            yield return new ValidationResult("The return date must be on or after the hire start.", [nameof(ExpectedEnd)]);
        }

        if (!Lines.Any(l => l.ModelId is not null))
        {
            yield return new ValidationResult("Add at least one item.", [nameof(Lines)]);
        }
    }
}

public sealed record ContractListItem(
    int Id,
    string Number,
    string CustomerName,
    string DepotCode,
    ContractStatus Status,
    DateOnly HireStart,
    DateOnly ExpectedEnd,
    int Items,
    bool Overdue);

public sealed class ContractListViewModel
{
    public required IReadOnlyList<ContractListItem> Contracts { get; init; }

    public ContractStatus? Status { get; init; }

    public string? Query { get; init; }

    public required IReadOnlyDictionary<ContractStatus, int> Counts { get; init; }
}

public sealed record AssetChoice(int Id, string AssetTag, int? HoursMeter, DateOnly? NextInspectionDue, bool InspectionOverdue);

public sealed class ContractLineView
{
    public required ContractLine Line { get; init; }

    public required IReadOnlyList<AssetChoice> AvailableAssets { get; init; }

    public decimal ChargeToDate { get; init; }

    public int DaysOut { get; init; }

    public bool Overdue { get; init; }
}

public sealed class ContractDetailsViewModel
{
    public required Contract Contract { get; init; }

    public required IReadOnlyList<ContractLineView> Lines { get; init; }

    public required IReadOnlyList<Invoice> Invoices { get; init; }

    public string? QuoteNumber { get; init; }

    public required DateOnly Today { get; init; }

    public bool CustomerOnStop => Contract.Customer?.OnStop == true;
}

public sealed class ContractFormPage
{
    public required NewContractForm Form { get; init; }

    public required IReadOnlyList<Catalogue.DepotOption> Depots { get; init; }

    public required IReadOnlyList<Catalogue.ModelCard> Models { get; init; }

    public required IReadOnlyList<Quotes.CustomerOption> Customers { get; init; }
}
