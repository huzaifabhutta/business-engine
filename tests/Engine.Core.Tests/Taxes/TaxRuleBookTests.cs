using Engine.Core.Taxes;

namespace Engine.Core.Tests.Taxes;

public sealed class TaxRuleBookTests
{
    private static readonly DateOnly Start = new(2026, 7, 1);

    [Fact]
    public void Uses_the_newest_rule_that_has_started()
    {
        var book = new TaxRuleBook([Rule(16, Start), Rule(17, Start.AddYears(1)), Rule(15, Start.AddYears(-1))]);

        Assert.Equal(15m, Rate(book, Start.AddDays(-1)));
        Assert.Equal(16m, Rate(book, Start));
        Assert.Equal(16m, Rate(book, Start.AddYears(1).AddDays(-1)));
        Assert.Equal(17m, Rate(book, Start.AddYears(1)));
    }

    [Fact]
    public void A_rule_for_the_payment_kind_goes_before_a_general_rule_of_the_same_date()
    {
        var book = new TaxRuleBook([Rule(16, Start), Rule(8, Start, PaymentKind.Digital), Rule(10, Start.AddDays(5))]);

        Assert.Equal(8m, Rate(book, Start, PaymentKind.Digital));
        Assert.Equal(16m, Rate(book, Start));
        Assert.Equal(10m, Rate(book, Start.AddDays(5), PaymentKind.Digital));
    }

    [Theory]
    [Trait("Requirement", "CAL-9")]
    [InlineData("SRB", "standard", 0)]
    [InlineData("PRA", "exempt", 0)]
    [InlineData("PRA", "standard", -1)]
    public void A_missing_rate_is_refused_and_described(string authority, string category, int days)
    {
        var book = new TaxRuleBook([Rule(16, Start)]);
        var date = Start.AddDays(days);

        var message = Refused.With(
            "tax.rate-missing", () => book.RateFor(authority, category, PaymentKind.Digital, date, OperatingMode.Test));

        Assert.Contains(authority, message, StringComparison.Ordinal);
        Assert.Contains(category, message, StringComparison.Ordinal);
        Assert.Contains("Digital", message, StringComparison.Ordinal);
        Assert.Contains(days == 0 ? "2026-07-01" : "2026-06-30", message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Requirement", "TAX-10")]
    public void Live_sales_need_a_confirmed_rate()
    {
        var unconfirmed = new TaxRuleBook([Rule(16, Start)]);
        var confirmed = new TaxRuleBook([Rule(16, Start) with { Confirmation = new("Tax adviser", Start) }]);

        Assert.Equal(16m, Rate(unconfirmed, Start));
        Assert.Equal(16m, confirmed.RateFor("PRA", "standard", PaymentKind.Cash, Start, OperatingMode.Live).Percent);
        Refused.With(
            "tax.rate-unconfirmed", () => unconfirmed.RateFor("PRA", "standard", PaymentKind.Cash, Start, OperatingMode.Live));
    }

    [Fact]
    public void Contradicting_rules_are_refused()
    {
        Refused.With("tax.rules-conflict", () => _ = new TaxRuleBook([Rule(16, Start), Rule(17, Start)]));
        Refused.With("tax.rules-conflict", () => _ = new TaxRuleBook(
            [Rule(8, Start, PaymentKind.Digital), Rule(5, Start, PaymentKind.Digital)]));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100.01)]
    [InlineData(5.125)]
    public void Impossible_rates_are_refused(decimal percent) =>
        Refused.With("tax.rate-invalid", () => _ = new TaxRate(percent));

    [Fact]
    public void A_bill_is_digital_only_when_every_payment_is()
    {
        Assert.Equal(PaymentKind.Digital, PaymentKinds.ForWholeBill([PaymentKind.Digital, PaymentKind.Digital]));
        Assert.Equal(PaymentKind.Cash, PaymentKinds.ForWholeBill([PaymentKind.Digital, PaymentKind.Cash]));
        Assert.Equal(PaymentKind.Cash, PaymentKinds.ForWholeBill([]));
    }

    private static TaxRule Rule(decimal percent, DateOnly startsOn, PaymentKind? kind = null) =>
        new("PRA", "standard", kind, new TaxRate(percent), startsOn, null);

    private static decimal Rate(TaxRuleBook book, DateOnly date, PaymentKind kind = PaymentKind.Cash) =>
        book.RateFor("PRA", "standard", kind, date, OperatingMode.Test).Percent;
}
