// Built by Junaid Malik · Simam Digital
using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Domain.Catalogue;
using Simam.Hire.Domain.Hires;
using Simam.Hire.Domain.Operations;

namespace Simam.Hire.IntegrationTests;

/// <summary>Booking takes stock, so it can't promise more than the depot has free on the dates.</summary>
public sealed class BookingTests(HireApp app)
{
    private sealed record Stock(int DepotId, int CustomerId, int ModelId, string ModelName);

    /// <summary>A bulk model of its own with 10 at Leeds, so parallel tests can't change what is free.</summary>
    private Task<Stock> TenFreeAsync() => app.WithDbAsync(async db =>
    {
        var depot = await db.Depots.SingleAsync(d => d.Code == "LDS");
        var id = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var model = new EquipmentModel
        {
            CategoryId = await db.Models.Where(m => !m.IsSerialised).Select(m => m.CategoryId).FirstAsync(),
            Code = $"TST-{id}",
            Name = $"Test barrier {id}",
            Description = "Made by a test",
            DayRate = 1m,
            WeekRate = 3m,
            IsSerialised = false,
        };
        db.Add(new BulkStock { Model = model, DepotId = depot.Id, Quantity = 10 });
        await db.SaveChangesAsync();
        var customerId = await db.Customers.Where(c => !c.OnStop && c.AccountNumber.StartsWith('C')).OrderBy(c => c.Id).Select(c => c.Id).FirstAsync();
        return new Stock(depot.Id, customerId, model.Id, model.Name);
    });

    private static Dictionary<string, string> Form(Stock stock, params int[] quantities)
    {
        var form = new Dictionary<string, string>
        {
            ["Form.CustomerId"] = stock.CustomerId.ToString(CultureInfo.InvariantCulture),
            ["Form.DepotId"] = stock.DepotId.ToString(CultureInfo.InvariantCulture),
            ["Form.HireStart"] = Arrange.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["Form.ExpectedEnd"] = Arrange.Today.AddDays(6).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["Form.SiteAddress"] = "Test site, Hunslet Road, Leeds",
        };
        for (var i = 0; i < quantities.Length; i++)
        {
            form[$"Form.Lines[{i}].ModelId"] = stock.ModelId.ToString(CultureInfo.InvariantCulture);
            form[$"Form.Lines[{i}].Quantity"] = quantities[i].ToString(CultureInfo.InvariantCulture);
        }

        return form;
    }

    private static Task<HttpResponseMessage> BookAsync(HttpClient client, Stock stock, params int[] quantities) =>
        client.PostFormAsync("/office/contracts/create", "/office/contracts/create", Form(stock, quantities));

    private Task<int> BookedAsync(Stock stock) =>
        app.WithDbAsync(db => db.ContractLines.Where(l => l.ModelId == stock.ModelId).SumAsync(l => l.Quantity));

    [Fact]
    public async Task Everything_free_can_be_booked_and_then_nothing_more()
    {
        var stock = await TenFreeAsync();
        using var client = await app.SignedInAsAsync(Roles.Counter);
        (await client.FollowAsync(await BookAsync(client, stock, 10))).ShouldContain("booked.");

        var refused = await BookAsync(client, stock, 1);
        refused.StatusCode.ShouldBe(HttpStatusCode.OK);
        var page = WebUtility.HtmlDecode(await refused.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        page.ShouldContain($"No {stock.ModelName} is free");
        page.ShouldContain("Test site, Hunslet Road, Leeds"); // what was typed is still on the form
        (await BookedAsync(stock)).ShouldBe(10);
    }

    [Fact]
    public async Task The_same_item_on_two_rows_is_added_up()
    {
        var stock = await TenFreeAsync();
        using var client = await app.SignedInAsAsync(Roles.Counter);
        var refused = await BookAsync(client, stock, 6, 6);
        WebUtility.HtmlDecode(await refused.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain($"Only 10 of {stock.ModelName} are free");
        (await BookedAsync(stock)).ShouldBe(0);
    }

    [Fact]
    public async Task Two_counters_booking_at_once_cannot_both_take_the_last_of_it()
    {
        var stock = await TenFreeAsync();
        using var one = await app.SignedInAsAsync(Roles.Counter);
        using var two = await app.SignedInAsAsync(Roles.DepotManager);
        await Task.WhenAll(BookAsync(one, stock, 7), BookAsync(two, stock, 7));
        (await BookedAsync(stock)).ShouldBe(7);
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(11, false)]
    public async Task An_accepted_quote_converts_only_when_the_stock_is_free(int quantity, bool converts)
    {
        var stock = await TenFreeAsync();
        var quoteId = await app.WithDbAsync(async db =>
        {
            var quote = new Quote
            {
                Number = $"Q-T{Guid.NewGuid():N}"[..10],
                CustomerId = stock.CustomerId,
                DepotId = stock.DepotId,
                Status = QuoteStatus.Accepted,
                HireStart = Arrange.Today,
                HireEnd = Arrange.Today.AddDays(6),
                ValidUntil = Arrange.Today.AddDays(14),
                CreatedAt = DateTimeOffset.UtcNow,
                CreatedBy = "Test arrange",
            };
            quote.Lines.Add(new QuoteLine { ModelId = stock.ModelId, Quantity = quantity, DayRate = 1m, WeekRate = 3m, LineTotal = 3m * quantity });
            db.Quotes.Add(quote);
            await db.SaveChangesAsync();
            return quote.Id;
        });

        using var client = await app.SignedInAsAsync(Roles.Counter);
        var page = await client.FollowAsync(await client.PostFormAsync($"/office/quotes/details/{quoteId}", $"/office/quotes/convert/{quoteId}", []));
        if (!converts)
        {
            page.ShouldContain($"Only 10 of {stock.ModelName} are free");
        }

        (await BookedAsync(stock)).ShouldBe(converts ? quantity : 0);
        (await app.WithDbAsync(db => db.Quotes.Where(q => q.Id == quoteId).Select(q => q.Status).SingleAsync())).ShouldBe(converts ? QuoteStatus.Converted : QuoteStatus.Accepted);
    }
}
