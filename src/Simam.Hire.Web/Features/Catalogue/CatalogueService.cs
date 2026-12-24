// Built by Junaid Malik · Simam Digital
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Data;
using Simam.Hire.Data.Procedures;
using Simam.Hire.Domain.Catalogue;
using Simam.Hire.Domain.Pricing;

namespace Simam.Hire.Web.Features.Catalogue;

public sealed record CategoryCard(int Id, string Slug, string Name, string Icon, string Summary, int ModelCount, decimal FromDayRate);

public sealed record ModelCard(int Id, string Code, string Name, string CategoryName, string CategorySlug, string Icon, decimal DayRate, decimal WeekRate, string? TicketRequired, bool IsSerialised);

public sealed record DepotOption(int Id, string Code, string Name);

public sealed class CatalogueIndexViewModel
{
    public required IReadOnlyList<CategoryCard> Categories { get; init; }

    public required IReadOnlyList<ModelCard> Models { get; init; }

    public CategoryCard? Category { get; init; }

    public string? Query { get; init; }
}

/// <summary>The availability form on a product page. Dates default to tomorrow for a week.</summary>
public sealed class AvailabilityForm : IValidatableObject
{
    [DataType(DataType.Date)]
    [Display(Name = "From")]
    public DateOnly? From { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "To")]
    public DateOnly? To { get; set; }

    [Display(Name = "Depot")]
    public int? DepotId { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From is { } from && To is { } to)
        {
            if (to < from)
            {
                yield return new ValidationResult("The return date must be on or after the start date.", [nameof(To)]);
            }
            else if (to.DayNumber - from.DayNumber > 365)
            {
                yield return new ValidationResult("Check a year or less at a time.", [nameof(To)]);
            }
        }
    }
}

public sealed class ModelDetailsViewModel
{
    public required EquipmentModel Model { get; init; }

    public required string Icon { get; init; }

    public required IReadOnlyList<(string Label, string Value)> Specifications { get; init; }

    public required AvailabilityForm Form { get; init; }

    public required IReadOnlyList<DepotOption> Depots { get; init; }

    /// <summary>Null until the customer has checked dates.</summary>
    public IReadOnlyList<AvailabilityRow>? Availability { get; init; }

    public int ChargeableDays { get; init; }

    public decimal EstimatedCharge { get; init; }

    public required IReadOnlyList<ModelCard> Related { get; init; }
}

public sealed class CatalogueService(HireDbContext db, IHireProcedures procedures, TimeProvider clock)
{
    public DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().Date);

    public async Task<IReadOnlyList<CategoryCard>> CategoriesAsync(CancellationToken ct) =>
        await db.Categories.AsNoTracking()
            .OrderBy(c => c.SortOrder)
            .Select(c => new CategoryCard(
                c.Id, c.Slug, c.Name, c.Icon, c.Summary,
                c.Models.Count(m => m.IsActive),
                c.Models.Where(m => m.IsActive).Min(m => (decimal?)m.DayRate) ?? 0))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<DepotOption>> DepotsAsync(CancellationToken ct) =>
        await db.Depots.AsNoTracking().Where(d => d.IsActive).OrderBy(d => d.Name)
            .Select(d => new DepotOption(d.Id, d.Code, d.Name)).ToListAsync(ct);

    public async Task<CatalogueIndexViewModel> IndexAsync(string? categorySlug, string? query, CancellationToken ct)
    {
        var categories = await CategoriesAsync(ct);
        var category = categories.FirstOrDefault(c => c.Slug == categorySlug);
        var models = Models();
        if (category is not null)
        {
            models = models.Where(m => m.CategoryId == category.Id);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.Trim();
            models = models.Where(m => m.Name.Contains(q) || m.Code.Contains(q) || m.Description.Contains(q) || m.Category!.Name.Contains(q));
        }

        return new CatalogueIndexViewModel
        {
            Categories = categories,
            Category = category,
            Query = query,
            Models = await models.OrderBy(m => m.Category!.SortOrder).ThenBy(m => m.DayRate).Select(ToCard).ToListAsync(ct),
        };
    }

    public async Task<IReadOnlyList<ModelCard>> FeaturedAsync(CancellationToken ct) =>
        await Models().Where(m => m.IsSerialised).OrderByDescending(m => m.Assets.Count).Take(6).Select(ToCard).ToListAsync(ct);

    public async Task<ModelDetailsViewModel?> DetailsAsync(string code, AvailabilityForm form, bool check, CancellationToken ct)
    {
        var model = await db.Models.AsNoTracking().Include(m => m.Category).FirstOrDefaultAsync(m => m.Code == code && m.IsActive, ct);
        if (model is null)
        {
            return null;
        }

        form.From ??= Today.AddDays(1);
        form.To ??= form.From.Value.AddDays(6);
        IReadOnlyList<AvailabilityRow>? availability = null;
        if (check)
        {
            availability = await procedures.GetAvailabilityAsync(
                new AvailabilityQuery(form.From.Value, form.To.Value, ModelId: model.Id, DepotId: form.DepotId), ct);
        }

        var days = HireCharge.ChargeableDays(form.From.Value, form.To.Value);
        var related = await Models().Where(m => m.CategoryId == model.CategoryId && m.Id != model.Id).Take(3).Select(ToCard).ToListAsync(ct);

        return new ModelDetailsViewModel
        {
            Model = model,
            Icon = model.Category!.Icon,
            Specifications = ParseSpecifications(model.Specifications),
            Form = form,
            Depots = await DepotsAsync(ct),
            Availability = availability,
            ChargeableDays = days,
            EstimatedCharge = HireCharge.ForDays(model.DayRate, model.WeekRate, days),
            Related = related,
        };
    }

    public static IReadOnlyList<(string Label, string Value)> ParseSpecifications(string specs) =>
        specs.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split(':', 2, StringSplitOptions.TrimEntries))
            .Select(p => p.Length == 2 ? (p[0], p[1]) : (p[0], ""))
            .ToList();

    private IQueryable<EquipmentModel> Models() => db.Models.AsNoTracking().Where(m => m.IsActive);

    private static readonly System.Linq.Expressions.Expression<Func<EquipmentModel, ModelCard>> ToCard = m =>
        new ModelCard(m.Id, m.Code, m.Name, m.Category!.Name, m.Category.Slug, m.Category.Icon, m.DayRate, m.WeekRate, m.TicketRequired, m.IsSerialised);
}
