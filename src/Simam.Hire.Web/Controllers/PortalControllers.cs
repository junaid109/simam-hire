// Built by Junaid Malik · Simam Digital
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Simam.Hire.Domain.Operations;
using Simam.Hire.Web.Features.Billing;
using Simam.Hire.Web.Features.Catalogue;
using Simam.Hire.Web.Features.Contracts;
using Simam.Hire.Web.Features.Portal;
using Simam.Hire.Web.Features.Quotes;
using Simam.Hire.Web.Infrastructure;

namespace Simam.Hire.Web.Controllers;

public sealed record HomeViewModel(IReadOnlyList<CategoryCard> Categories, IReadOnlyList<ModelCard> Featured, IReadOnlyList<DepotOption> Depots, DateOnly Today);

public sealed class HomeController(CatalogueService catalogue) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(new HomeViewModel(await catalogue.CategoriesAsync(ct), await catalogue.FeaturedAsync(ct), await catalogue.DepotsAsync(ct), catalogue.Today));

    public IActionResult About() => View();

    [Route("error/{code:int?}")]
    public IActionResult Error(int? code) => View(code ?? 500);
}

[Route("equipment")]
public sealed class CatalogueController(CatalogueService catalogue) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? category, string? q, CancellationToken ct) =>
        View(await catalogue.IndexAsync(category, q, ct));

    /// <summary>Product page. Adding <c>check=true</c> (the form's button) runs the availability procedure.</summary>
    [HttpGet("{code}")]
    public async Task<IActionResult> Details(string code, AvailabilityForm form, bool check, CancellationToken ct)
    {
        var model = await catalogue.DetailsAsync(code, form, check && ModelState.IsValid, ct);
        return model is null ? NotFound() : View(model);
    }
}

[Authorize(Roles = Roles.Customer)]
[Route("quotes")]
public sealed class QuoteRequestsController(QuoteService quotes, ICurrentUser user) : Controller
{
    [HttpGet("new")]
    public async Task<IActionResult> New(int? model, DateOnly? from, DateOnly? to, int? depot, CancellationToken ct)
    {
        var form = new QuoteRequestForm { DepotId = depot, HireStart = from, HireEnd = to };
        if (model is not null)
        {
            form.Lines.Add(new QuoteLineInput { ModelId = model, Quantity = 1 });
        }

        return View(await quotes.FormPageAsync(form, null, null, withCustomers: false, ct));
    }

    [HttpPost("new")]
    public async Task<IActionResult> New(QuoteRequestForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(await quotes.FormPageAsync(form, null, null, withCustomers: false, ct));
        }

        var quote = await quotes.RequestAsync(user.CustomerId!.Value, form, ct);
        TempData.Success($"Quote request {quote.Number} sent. Your depot will price it and get back to you, usually within the working day.");
        return RedirectToAction(nameof(AccountController.Quote), "Account", new { id = quote.Id });
    }
}

[Authorize(Roles = Roles.Customer)]
[Route("my-hires")]
public sealed class AccountController(PortalService portal, QuoteService quotes, ContractService contracts, BillingService billing, ICurrentUser user) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var model = await portal.AccountAsync(user.CustomerId!.Value, ct);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet("contracts/{id:int}")]
    public async Task<IActionResult> Contract(int id, CancellationToken ct)
    {
        var model = await contracts.DetailsAsync(id, user.CustomerId, ct);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet("quotes/{id:int}")]
    public async Task<IActionResult> Quote(int id, CancellationToken ct)
    {
        var model = await quotes.DetailsAsync(id, user.CustomerId, ct);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost("quotes/{id:int}/accept")]
    public async Task<IActionResult> Accept(int id, CancellationToken ct)
    {
        await quotes.AcceptAsync(id, user.CustomerId, ct);
        TempData.Success("Quote accepted. The depot will confirm the booking and delivery with you.");
        return RedirectToAction(nameof(Quote), new { id });
    }

    [HttpGet("invoices/{id:int}")]
    public async Task<IActionResult> Invoice(int id, CancellationToken ct)
    {
        var model = await billing.InvoiceAsync(id, user.CustomerId, null, ct);
        return model is null ? NotFound() : View(model);
    }
}
