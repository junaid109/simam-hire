// Built by Junaid Malik · Simam Digital
using System.Net;
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Domain.Operations;

namespace Simam.Hire.IntegrationTests;

/// <summary>Every screen renders for the role that uses it. Catches view and model mismatches the compiler can't.</summary>
public sealed class PageSmokeTests(HireApp app)
{
    public static TheoryData<string> OfficeAndSystemPages =>
    [
        "/office", "/office/customers", "/office/customers?onStop=true", "/office/customers/create",
        "/office/quotes", "/office/quotes?status=Requested", "/office/quotes/create",
        "/office/contracts", "/office/contracts?status=Closed", "/office/contracts/create",
        "/office/availability", "/office/availability?days=42", "/office/stock", "/office/stock?all=true", "/office/stock/assets",
        "/office/invoicing", "/office/reports/utilisation",
        "/system", "/system/health", "/system/jobs", "/system/timings", "/system/users", "/system/users/create",
        "/system/audit", "/system/settings",
    ];

    public static TheoryData<string> PortalPages => ["/", "/equipment", "/home/about", "/my-hires", "/quotes/new"];

    [Theory]
    [MemberData(nameof(OfficeAndSystemPages))]
    public async Task Office_and_system_pages_render_for_an_administrator(string page)
    {
        using var client = await app.SignedInAsAsync(Roles.Administrator);
        await RendersAsync(client, page);
    }

    [Theory]
    [MemberData(nameof(PortalPages))]
    public async Task Portal_pages_render_for_a_customer(string page)
    {
        using var client = await app.SignedInAsAsync(Roles.Customer);
        await RendersAsync(client, page);
    }

    [Fact]
    public async Task Record_pages_render_for_seeded_records()
    {
        var ids = await app.WithDbAsync(async db => new
        {
            Customer = await db.Customers.OrderBy(c => c.Id).Select(c => c.Id).FirstAsync(),
            Quote = await db.Quotes.OrderByDescending(q => q.Id).Select(q => q.Id).FirstAsync(),
            Contract = await db.Contracts.Where(c => c.Lines.Any()).OrderByDescending(c => c.Id).Select(c => c.Id).FirstAsync(),
            Asset = await db.Assets.OrderBy(a => a.Id).Select(a => a.Id).FirstAsync(),
            Invoice = await db.Invoices.OrderByDescending(i => i.Id).Select(i => i.Id).FirstAsync(),
        });
        using var client = await app.SignedInAsAsync(Roles.Administrator);
        foreach (var page in new[]
        {
            $"/office/customers/details/{ids.Customer}", $"/office/customers/edit/{ids.Customer}",
            $"/office/quotes/details/{ids.Quote}", $"/office/contracts/details/{ids.Contract}",
            $"/office/stock/asset/{ids.Asset}", $"/office/invoicing/invoice/{ids.Invoice}", "/system/users/edit/1",
        })
        {
            await RendersAsync(client, page);
        }
    }

    private static async Task RendersAsync(HttpClient client, string page)
    {
        var response = await client.GetAsync(page, TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, $"{page}: {html[..Math.Min(400, html.Length)]}");
        html.ShouldContain("Built by Junaid Malik", customMessage: $"{page} has no watermark footer");
    }
}
