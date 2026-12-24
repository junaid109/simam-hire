// Built by Junaid Malik · Simam Digital
using System.ComponentModel.DataAnnotations;
using Simam.Hire.Domain.Customers;
using Simam.Hire.Web.Features.Customers;

namespace Simam.Hire.UnitTests.Customers;

public sealed class CustomerEditModelTests
{
    private static CustomerEditModel Valid() => new()
    {
        Name = "Wharfedale Scaffolding Ltd",
        AccountType = AccountType.Credit,
        ContactName = "Priya Marsden",
        Email = "accounts@wharfedale-scaffolding.example",
        Phone = "0113 496 0412",
        AddressLine1 = "Unit 4, Canal Wharf",
        Town = "Leeds",
        Postcode = "LS11 5PS",
        CreditLimit = 7500m,
    };

    private static List<ValidationResult> Errors(CustomerEditModel model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void A_complete_credit_account_is_valid() => Errors(Valid()).ShouldBeEmpty();

    [Theory]
    [InlineData("LS10 1QX")]
    [InlineData("ls101qx")]
    [InlineData("M17 1AB")]
    [InlineData("YO30 4XZ")]
    public void Real_postcode_shapes_are_accepted(string postcode)
    {
        var model = Valid();
        model.Postcode = postcode;
        Errors(model).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("LEEDS")]
    [InlineData("12345")]
    [InlineData("LS10 QX1")]
    public void Malformed_postcodes_are_rejected(string postcode)
    {
        var model = Valid();
        model.Postcode = postcode;
        Errors(model).ShouldContain(e => e.MemberNames.Contains(nameof(CustomerEditModel.Postcode)));
    }

    [Theory]
    [InlineData("01632 960 123")]
    [InlineData("07700 900 314")]
    [InlineData("+44 113 496 0180")]
    public void Uk_phone_numbers_are_accepted(string phone)
    {
        var model = Valid();
        model.Phone = phone;
        Errors(model).ShouldBeEmpty();
    }

    [Fact]
    public void A_foreign_or_short_phone_number_is_rejected()
    {
        var model = Valid();
        model.Phone = "555-0199";
        Errors(model).ShouldContain(e => e.MemberNames.Contains(nameof(CustomerEditModel.Phone)));
    }

    [Fact]
    public void Putting_an_account_on_stop_needs_a_reason()
    {
        var model = Valid();
        model.OnStop = true;
        Errors(model).ShouldContain(e => e.MemberNames.Contains(nameof(CustomerEditModel.OnStopReason)));
        model.OnStopReason = "Cheque returned unpaid";
        Errors(model).ShouldBeEmpty();
    }

    [Fact]
    public void Cash_customers_have_no_credit_limit()
    {
        var model = Valid();
        model.AccountType = AccountType.Cash;
        Errors(model).ShouldContain(e => e.MemberNames.Contains(nameof(CustomerEditModel.CreditLimit)));
    }

    [Theory]
    [InlineData("ls101qx", "LS10 1QX")]
    [InlineData("m17 1ab", "M17 1AB")]
    [InlineData(" YO30  4XZ ", "YO30 4XZ")]
    public void Postcodes_are_stored_in_the_standard_form(string input, string expected) =>
        CustomerEditModel.NormalisePostcode(input.Trim()).ShouldBe(expected);
}
