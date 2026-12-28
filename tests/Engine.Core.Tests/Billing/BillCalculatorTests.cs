using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Core.Taxes;
using static Engine.Core.Tests.Billing.BillExamples;

namespace Engine.Core.Tests.Billing;

public sealed class BillCalculatorTests
{
    // The order in specification 5.3: 1 at 1,800 and 4 at 50, with 100 off the whole bill.
    private static readonly BillLineRequest[] SpecificationOrder = [Line(1, 1800), Line(4, 50)];

    [Theory]
    [Trait("Requirement", "CAL-4")]
    [InlineData(PaymentKind.Cash, "1900.00", "304.00", "2204.00")]
    [InlineData(PaymentKind.Digital, "1900.00", "152.00", "2052.00")]
    public void Punjab_example_is_exact(PaymentKind kind, string net, string tax, string total) =>
        AssertBill(net, tax, total, Calculate(SpecificationOrder, 100, Punjab, kind));

    [Fact]
    [Trait("Requirement", "CAL-6")]
    public void Sindh_example_taxes_the_amount_before_discount() =>
        AssertBill("1900.00", "300.00", "2200.00", Calculate(SpecificationOrder, 100, Sindh));

    [Fact]
    [Trait("Requirement", "CAL-6")]
    public void Tax_before_discount_also_ignores_the_line_discount() =>
        AssertBill("90.00", "15.00", "105.00", Calculate([Line(1, 100, discount: 10)], authority: Sindh));

    [Fact]
    [Trait("Requirement", "CAL-5")]
    public void Price_including_tax_is_split_without_changing_what_the_customer_pays()
    {
        AssertBill("100.00", "18.00", "118.00", Calculate([Line(1, 118, category: "goods", basis: PriceBasis.IncludesTax)]));
        AssertBill("84.74", "15.25", "99.99", Calculate([Line(1, 99.99m, category: "goods", basis: PriceBasis.IncludesTax)]));
    }

    [Fact]
    [Trait("Requirement", "CAL-3")]
    public void Bill_discount_is_shared_exactly()
    {
        var bill = Calculate([Line(1, 100), Line(1, 100), Line(1, 100)], 100);
        Assert.Equal(["33.33", "33.34", "33.33"], bill.Lines.Select(l => l.Discount.ToString()));
    }

    [Fact]
    [Trait("Requirement", "CAL-8")]
    public void One_bill_can_mix_categories_and_price_types()
    {
        var bill = Calculate([Line(2, 100), Line(1, 118, category: "goods", basis: PriceBasis.IncludesTax), Line(1, 50, category: "exempt")]);

        Assert.Equal(["32.00", "18.00", "0.00"], bill.Lines.Select(l => l.Tax.ToString()));
        Assert.Equal(["16%", "18%", "0%"], bill.Lines.Select(l => l.Rate.ToString()));
        AssertBill("350.00", "50.00", "400.00", bill);
    }

    [Fact]
    [Trait("Requirement", "CAL-7")]
    public void Price_including_tax_is_refused_when_tax_comes_before_the_discount() =>
        Refused.With("bill.price-basis-unsupported", () => Calculate([Line(1, 118, basis: PriceBasis.IncludesTax)], authority: Sindh));

    [Fact]
    public void Impossible_bills_are_refused()
    {
        Refused.With("bill.empty", () => Calculate([]));
        Refused.With("bill.quantity-invalid", () => Calculate([Line(0, 10)]));
        Refused.With("bill.quantity-invalid", () => Calculate([Line(-1, 10)]));
        Refused.With("bill.price-invalid", () => Calculate([Line(1, -10)]));
        Refused.With("bill.discount-invalid", () => Calculate([Line(1, 10, discount: -1)]));
        Refused.With("bill.discount-invalid", () => Calculate([Line(1, 10)], -1));
        Refused.With("bill.discount-too-large", () => Calculate([Line(1, 10, discount: 10.01m)]));
        Refused.With("bill.discount-too-large", () => Calculate([Line(1, 10, discount: 1)], 9.01m));
        Refused.With("tax.rate-missing", () => Calculate([Line(1, 10, category: "unknown")]));
    }

    [Fact]
    public void Free_items_and_full_discounts_are_allowed()
    {
        AssertBill("0.00", "0.00", "0.00", Calculate([Line(1, 0)]));
        AssertBill("0.00", "0.00", "0.00", Calculate([Line(1, 10), Line(2, 0)], 10));
    }

    [Fact]
    public void Very_large_bills_stay_exact()
    {
        var bill = Calculate([Line(1, 400_000_000_000.01m), Line(1, 400_000_000_000.02m)], 0.01m);
        Assert.Equal(new Money(800_000_000_000.02m), bill.Net);
        Assert.Equal(new Money(0.01m), bill.Discount);
    }

    private static void AssertBill(string net, string tax, string total, Bill bill) =>
        Assert.Equal((net, tax, total), (bill.Net.ToString(), bill.Tax.ToString(), bill.Total.ToString()));
}
