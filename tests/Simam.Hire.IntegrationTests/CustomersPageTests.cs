// Built by Junaid Malik · Simam Digital
using System.Net;
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Domain.Operations;

namespace Simam.Hire.IntegrationTests;

/// <summary>The customer screens: the web replacement for the legacy customer lookup (docs/migration/customers.md).</summary>
public sealed class CustomersPageTests(HireApp app)
{
    [Fact]
    public async Task The_back_office_needs_a_signed_in_member_of_staff()
    {
        using var client = app.Anonymous();
        var response = await client.GetAsync("/office/customers", TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.AbsolutePath.ShouldBe("/sign-in");
    }

    [Fact]
    public async Task Customers_on_the_portal_cannot_open_the_back_office()
    {
        using var client = await app.SignedInAsAsync(Roles.Customer);
        var response = await client.GetAsync("/office/customers", TestContext.Current.CancellationToken);
        response.Headers.Location!.AbsolutePath.ShouldBe("/access-denied");
    }

    [Fact]
    public async Task The_counter_can_search_customers_by_postcode()
    {
        using var client = await app.SignedInAsAsync(Roles.Counter);
        var customer = await app.WithDbAsync(db => db.Customers.OrderBy(c => c.Id).FirstAsync());
        var html = WebUtility.HtmlDecode(await client.GetStringAsync($"/office/customers?q={Uri.EscapeDataString(customer.Postcode)}", TestContext.Current.CancellationToken));
        html.ShouldContain(customer.Name);
        html.ShouldContain(customer.AccountNumber);
    }

    [Fact]
    public async Task Only_a_depot_manager_can_open_an_account()
    {
        using var client = await app.SignedInAsAsync(Roles.Counter);
        var response = await client.GetAsync("/office/customers/create", TestContext.Current.CancellationToken);
        response.Headers.Location!.AbsolutePath.ShouldBe("/access-denied");
    }

    [Fact]
    public async Task A_bad_postcode_is_shown_against_the_field_and_nothing_is_saved()
    {
        using var client = await app.SignedInAsAsync(Roles.DepotManager);
        // Other tests open accounts in parallel, so look for this one by name rather than counting.
        const string name = "Aire Valley Fencing Ltd";
        var response = await client.PostFormAsync("/office/customers/create", "/office/customers/create", NewCustomer(name, postcode: "LEEDS"));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("Enter a real UK postcode");
        (await app.WithDbAsync(db => db.Customers.AnyAsync(c => c.Name == name))).ShouldBeFalse();
    }

    [Fact]
    public async Task A_manager_opens_an_account_and_the_postcode_is_tidied()
    {
        using var client = await app.SignedInAsAsync(Roles.DepotManager);
        var name = $"Ryedale Drainage {Guid.NewGuid():N}"[..28];
        var page = await client.FollowAsync(await client.PostFormAsync("/office/customers/create", "/office/customers/create", NewCustomer(name, postcode: "yo304xz")));
        page.ShouldContain($"Account opened for {name}.");
        var saved = await app.WithDbAsync(db => db.Customers.SingleAsync(c => c.Name == name));
        saved.Postcode.ShouldBe("YO30 4XZ");
        saved.AccountNumber.ShouldStartWith("C");
        var entityId = saved.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        (await app.WithDbAsync(db => db.AuditLog.AnyAsync(a => a.EntityType == "Customer" && a.EntityId == entityId))).ShouldBeTrue();
    }

    [Fact]
    public async Task The_counter_can_edit_contact_details_but_not_the_credit_limit_or_stop()
    {
        var hire = await Arrange.ReservedHireAsync(app);
        using var client = await app.SignedInAsAsync(Roles.Counter);
        var fields = NewCustomer("Renamed By Counter Ltd", postcode: "LS10 1AA");
        fields["Form.CreditLimit"] = "250000";
        fields["Form.OnStop"] = "true";
        fields["Form.OnStopReason"] = "Counter tried to stop it";
        var page = await client.FollowAsync(await client.PostFormAsync($"/office/customers/edit/{hire.CustomerId}", $"/office/customers/edit/{hire.CustomerId}", fields));
        page.ShouldContain("need a depot manager");
        var saved = await app.WithDbAsync(db => db.Customers.SingleAsync(c => c.Id == hire.CustomerId));
        saved.Name.ShouldBe("Renamed By Counter Ltd");
        saved.CreditLimit.ShouldBe(5000m);
        saved.OnStop.ShouldBeFalse();
    }

    private static Dictionary<string, string> NewCustomer(string name, string postcode) => new()
    {
        ["Form.Name"] = name,
        ["Form.AccountType"] = "Credit",
        ["Form.ContactName"] = "Hannah Lister",
        ["Form.Email"] = "hannah@ryedale-drainage.example",
        ["Form.Phone"] = "01632 960 455",
        ["Form.AddressLine1"] = "Unit 2, Clifton Moor Gate",
        ["Form.Town"] = "York",
        ["Form.Postcode"] = postcode,
        ["Form.CreditLimit"] = "3000",
    };
}
