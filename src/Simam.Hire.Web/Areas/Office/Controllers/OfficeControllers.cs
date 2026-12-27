// Built by Junaid Malik · Simam Digital
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Simam.Hire.Domain.Billing;
using Simam.Hire.Domain.Catalogue;
using Simam.Hire.Domain.Hires;
using Simam.Hire.Domain.Operations;
using Simam.Hire.Web.Features.Billing;
using Simam.Hire.Web.Features.Contracts;
using Simam.Hire.Web.Features.Customers;
using Simam.Hire.Web.Features.Dashboard;
using Simam.Hire.Web.Features.Quotes;
using Simam.Hire.Web.Features.Stock;
using Simam.Hire.Web.Infrastructure;

namespace Simam.Hire.Web.Areas.Office.Controllers;

/// <summary>Base for the back office: staff only. Controllers stay thin: bind, validate, call a service, redirect.</summary>
[Area("Office")]
[Authorize(Roles = Roles.Staff)]
public abstract class OfficeController : Controller;

public sealed class DashboardController(OfficeDashboardService dashboard, ICurrentUser user) : OfficeController
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await dashboard.GetAsync(user.OfficeDepotId, ct));
}

public sealed class CustomersController(CustomerService customers, ICurrentUser user) : OfficeController
{
    public async Task<IActionResult> Index(string? q, bool onStop = false, int page = 1, CancellationToken ct = default) =>
        View(await customers.ListAsync(q, onStop, page, ct));

    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var model = await customers.DetailsAsync(id, ct);
        return model is null ? NotFound() : View(model);
    }

    [Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> Create(CancellationToken ct) =>
        View("Edit", await customers.FormAsync(new CustomerEditModel { HomeDepotId = user.DepotId }, null, null, ct));

    [HttpPost]
    [Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> Create([Bind(Prefix = "Form")] CustomerEditModel form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View("Edit", await customers.FormAsync(form, null, null, ct));
        }

        var id = await customers.CreateAsync(form, ct);
        TempData.Success($"Account opened for {form.Name}.");
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var existing = await customers.EditFormAsync(id, ct);
        return existing is null ? NotFound() : View(await customers.FormAsync(existing.Value.Form, id, existing.Value.AccountNumber, ct));
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, [Bind(Prefix = "Form")] CustomerEditModel form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            var existing = await customers.EditFormAsync(id, ct);
            return View(await customers.FormAsync(form, id, existing?.AccountNumber, ct));
        }

        await customers.UpdateAsync(id, form, user.IsManager, ct);
        TempData.Success(user.IsManager ? "Customer saved." : "Customer saved. Credit limit and stop changes need a depot manager.");
        return RedirectToAction(nameof(Details), new { id });
    }
}

public sealed class QuotesController(QuoteService quotes, ICurrentUser user) : OfficeController
{
    public async Task<IActionResult> Index(QuoteStatus? status, CancellationToken ct) => View(await quotes.ListAsync(status, user.OfficeDepotId, ct));

    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var model = await quotes.DetailsAsync(id, null, ct);
        return model is null ? NotFound() : View(model);
    }

    public async Task<IActionResult> Create(int? customerId, CancellationToken ct) =>
        View("Edit", await quotes.FormPageAsync(new QuoteForm
        {
            CustomerId = customerId,
            DepotId = user.OfficeDepotId ?? user.DepotId,
            HireStart = DateOnly.FromDateTime(DateTime.Today.AddDays(1)),
            HireEnd = DateOnly.FromDateTime(DateTime.Today.AddDays(7)),
        }, null, null, withCustomers: true, ct));

    [HttpPost]
    public async Task<IActionResult> Create([Bind(Prefix = "Form")] QuoteForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View("Edit", await quotes.FormPageAsync(form, null, null, withCustomers: true, ct));
        }

        var quote = await quotes.CreateAsync(form, ct);
        TempData.Success($"Quote {quote.Number} drafted at {Ui.Money(quote.NetTotal)} net. Check it, then send it.");
        return RedirectToAction(nameof(Details), new { id = quote.Id });
    }

    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var form = await quotes.EditFormAsync(id, ct);
        var details = await quotes.DetailsAsync(id, null, ct);
        return form is null || details is null ? NotFound() : View(await quotes.FormPageAsync(form, id, details.Quote.Number, withCustomers: true, ct));
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, [Bind(Prefix = "Form")] QuoteForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(await quotes.FormPageAsync(form, id, null, withCustomers: true, ct));
        }

        await quotes.UpdateAsync(id, form, ct);
        TempData.Success("Quote re-priced.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Send(int id, CancellationToken ct)
    {
        await quotes.SendAsync(id, ct);
        TempData.Success("Quote sent. The customer can accept it on the portal.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Accept(int id, CancellationToken ct)
    {
        await quotes.AcceptAsync(id, null, ct);
        TempData.Success("Quote marked as accepted. The items now show as provisional on the availability calendar.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Decline(int id, CancellationToken ct)
    {
        await quotes.DeclineAsync(id, ct);
        TempData.Success("Quote marked as declined.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Convert(int id, CancellationToken ct)
    {
        var contractId = await quotes.ConvertAsync(id, ct);
        TempData.Success("Contract created. Check each item out when it leaves the yard.");
        return RedirectToAction(nameof(ContractsController.Details), "Contracts", new { id = contractId });
    }
}

public sealed class ContractsController(ContractService contracts, QuoteService quotes, ICurrentUser user) : OfficeController
{
    public async Task<IActionResult> Index(ContractStatus? status, string? q, CancellationToken ct) =>
        View(await contracts.ListAsync(status, q, user.OfficeDepotId, ct));

    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var model = await contracts.DetailsAsync(id, null, ct);
        return model is null ? NotFound() : View(model);
    }

    public async Task<IActionResult> Create(int? customerId, CancellationToken ct) =>
        View(await FormPageAsync(new NewContractForm
        {
            CustomerId = customerId,
            DepotId = user.OfficeDepotId ?? user.DepotId,
            HireStart = DateOnly.FromDateTime(DateTime.Today),
            ExpectedEnd = DateOnly.FromDateTime(DateTime.Today.AddDays(6)),
        }, ct));

    [HttpPost]
    public async Task<IActionResult> Create([Bind(Prefix = "Form")] NewContractForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(await FormPageAsync(form, ct));
        }

        try
        {
            var contract = await contracts.CreateAsync(form, ct);
            TempData.Success($"Contract {contract.Number} booked.");
            return RedirectToAction(nameof(Details), new { id = contract.Id });
        }
        catch (HireRuleException ex)
        {
            // Back to the form with everything still filled in, so the counter can change the dates or the quantity.
            ModelState.AddModelError("", ex.Message);
            return View(await FormPageAsync(form, ct));
        }
    }

    private async Task<ContractFormPage> FormPageAsync(NewContractForm form, CancellationToken ct)
    {
        var page = await quotes.FormPageAsync(new QuoteForm { Lines = form.Lines }, null, null, withCustomers: true, ct);
        form.Lines = page.Form.Lines;
        return new ContractFormPage { Form = form, Depots = page.Depots, Models = page.Models, Customers = page.Customers };
    }

    [HttpPost("office/contracts/{id:int}/check-out")]
    public async Task<IActionResult> CheckOut(int id, CheckOutForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData.Error(FirstError());
            return RedirectToAction(nameof(Details), new { id });
        }

        await contracts.CheckOutAsync(id, form, ct);
        TempData.Success("Checked out. Hire is chargeable from today.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("office/contracts/{id:int}/off-hire")]
    public async Task<IActionResult> OffHire(int id, OffHireForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData.Error(FirstError());
            return RedirectToAction(nameof(Details), new { id });
        }

        await contracts.OffHireAsync(id, form, ct);
        TempData.Success($"Called off hire from {Ui.Date(form.OffHireDate)}. Book the collection.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("office/contracts/{id:int}/check-in")]
    public async Task<IActionResult> CheckIn(int id, CheckInForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData.Error(FirstError());
            return RedirectToAction(nameof(Details), new { id });
        }

        await contracts.CheckInAsync(id, form, ct);
        TempData.Success(form.ChargeAmount is > 0 ? "Checked in. The charge goes on the next invoice." : "Checked in.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("office/contracts/{id:int}/charges/{chargeId:int}/waive")]
    [Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> WaiveCharge(int id, int chargeId, CancellationToken ct)
    {
        await contracts.WaiveChargeAsync(id, chargeId, ct);
        TempData.Success("Charge waived.");
        return RedirectToAction(nameof(Details), new { id });
    }

    private string FirstError() =>
        ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault(m => m.Length > 0) ?? "Check the form and try again.";
}

public sealed class AvailabilityController(StockService stock, ICurrentUser user) : OfficeController
{
    public async Task<IActionResult> Index(int? depotId, int? categoryId, DateOnly? from, int days = 21, CancellationToken ct = default) =>
        View(await stock.CalendarAsync(depotId ?? user.OfficeDepotId ?? user.DepotId, categoryId, from, days, ct));
}

public sealed class StockController(StockService stock, ICurrentUser user) : OfficeController
{
    public async Task<IActionResult> Index(int? depotId, int? categoryId, bool all = false, CancellationToken ct = default) =>
        View(await stock.IndexAsync(all ? null : depotId ?? user.OfficeDepotId, categoryId, ct));

    public async Task<IActionResult> Assets(int? depotId, int? modelId, AssetStatus? status, string? q, CancellationToken ct) =>
        View(await stock.AssetsAsync(depotId, modelId, status, q, ct));

    public async Task<IActionResult> Asset(int id, CancellationToken ct)
    {
        var model = await stock.AssetAsync(id, ct);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> SetStatus(int id, AssetStatus status, CancellationToken ct)
    {
        await stock.SetStatusAsync(id, status, ct);
        TempData.Success($"Status changed to {Features.Words.Of(status)}.");
        return RedirectToAction(nameof(Asset), new { id });
    }

    [HttpPost]
    [Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> RecordInspection(int id, CancellationToken ct)
    {
        await stock.RecordInspectionAsync(id, ct);
        TempData.Success("Inspection recorded.");
        return RedirectToAction(nameof(Asset), new { id });
    }
}

[Authorize(Roles = Roles.Managers)]
public sealed class InvoicingController(BillingService billing) : OfficeController
{
    public async Task<IActionResult> Index(InvoiceStatus? status, string? q, CancellationToken ct) => View(await billing.IndexAsync(status, q, null, ct));

    [HttpPost]
    public async Task<IActionResult> Run([Bind(Prefix = "Form")] InvoiceRunForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(nameof(Index), await billing.IndexAsync(null, null, form, ct));
        }

        var result = await billing.RunAsync(form, ct);
        TempData.Success(result.InvoicesCreated == 0
            ? "Invoicing run finished. Nothing was due to invoice."
            : $"Invoicing run finished: {result.InvoicesCreated} invoices, {Ui.Money(result.TotalNet)} net plus {Ui.Money(result.TotalVat)} VAT.");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Invoice(int id, CancellationToken ct)
    {
        var model = await billing.InvoiceAsync(id, null, null, ct);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Credit([Bind(Prefix = "CreditForm")] CreditNoteForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            var model = await billing.InvoiceAsync(form.InvoiceId, null, form, ct);
            return model is null ? NotFound() : View(nameof(Invoice), model);
        }

        var result = await billing.IssueCreditAsync(form, ct);
        TempData.Success($"Credit note {result.Number} issued for {Ui.Money(result.Gross)} including VAT.");
        return RedirectToAction(nameof(Invoice), new { id = form.InvoiceId });
    }

    [HttpPost]
    public async Task<IActionResult> MarkPaid(int id, CancellationToken ct)
    {
        await billing.MarkPaidAsync(id, ct);
        TempData.Success("Invoice marked as paid.");
        return RedirectToAction(nameof(Invoice), new { id });
    }
}

public sealed class ReportsController(OfficeDashboardService dashboard, ICurrentUser user) : OfficeController
{
    public async Task<IActionResult> Utilisation(DateOnly? from, DateOnly? to, int? depotId, bool all = false, CancellationToken ct = default) =>
        View(await dashboard.UtilisationAsync(from, to, all ? null : depotId ?? user.OfficeDepotId, ct));
}
