using System.Diagnostics;
using System.Globalization;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Core.Taxes;
using static Engine.Core.Tests.Billing.BillExamples;

namespace Engine.Core.Tests.Billing;

public sealed class BillProofTests
{
    [Fact]
    [Trait("Requirement", "CAL-2")]
    [Trait("Requirement", "CAL-3")]
    public void Random_bills_always_add_up() => RandomCases.Run(100_000, random =>
    {
        var authority = random.Next(2) == 0 ? Punjab : Sindh;
        var lines = Enumerable.Range(0, random.Next(1, 13)).Select(_ => RandomLine(random, authority)).ToArray();
        var before = lines.Sum(l => Money.Round(l.Quantity.Value * l.UnitPrice.Amount).Amount);
        var lineDiscounts = lines.Sum(l => l.Discount.Amount);
        var billDiscount = Math.Round((before - lineDiscounts) * random.Next(0, 101) / 100m, 2, MidpointRounding.ToZero);

        var bill = Calculate(lines, billDiscount, authority, (PaymentKind)random.Next(2));

        Assert.Equal(lineDiscounts + billDiscount, bill.Discount.Amount);
        Assert.Equal(bill.Lines.Sum(l => l.Net.Amount), bill.Net.Amount);
        Assert.Equal(bill.Lines.Sum(l => l.Tax.Amount), bill.Tax.Amount);
        Assert.Equal(bill.Lines.Sum(l => l.Total.Amount), bill.Total.Amount);
        Assert.All(bill.Lines, l => Assert.True(l.Net >= Money.Zero && l.Tax >= Money.Zero && l.Discount >= Money.Zero));

        // What was charged must still be there: inside the price, or before tax.
        var taxInside = lines.Zip(bill.Lines).Where(p => p.First.PriceBasis == PriceBasis.IncludesTax).Sum(p => p.Second.Tax.Amount);
        Assert.Equal(before - bill.Discount.Amount, bill.Net.Amount + taxInside);
    });

    [Theory]
    [Trait("Requirement", "CAL-11")]
    [InlineData("en-US")]
    [InlineData("ur-PK")]
    [InlineData("de-DE")]
    public void The_language_of_the_computer_changes_nothing(string culture)
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

            var bill = Calculate([Line(0.25m, 1234.5m), Line(3, 99.99m, discount: 0.5m)], 12.34m);
            Assert.Equal("595.76 95.32 691.08", $"{bill.Net} {bill.Tax} {bill.Total}");

            var tooLarge = Refused.With("bill.discount-too-large", () => Calculate([Line(1, 1234.5m)], 2000));
            Assert.Equal("The discount is larger than the bill of 1234.50.", tooLarge);

            var tooPrecise = Refused.With("money.too-precise", () => _ = new Money(1.255m));
            Assert.Equal("1.255 has more than 2 decimal places.", tooPrecise);

            var missing = Refused.With("tax.rate-missing", () => Calculate([Line(1, 1, category: "unknown")]));
            Assert.Equal("No tax rate is set for PRA, category 'unknown', Cash payment, on 2026-12-28.", missing);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    [Trait("Requirement", "PRF-3")]
    public void A_bill_of_100_lines_takes_less_than_5_milliseconds()
    {
        var lines = Enumerable.Range(1, 100).Select(i => Line(i, i * 1.25m)).ToArray();
        for (var i = 0; i < 100; i++) Calculate(lines, 10);

        var times = Enumerable.Range(0, 200).Select(_ =>
        {
            var start = Stopwatch.GetTimestamp();
            Calculate(lines, 10);
            return Stopwatch.GetElapsedTime(start);
        }).Order().ToArray();

        Assert.True(times[190] < TimeSpan.FromMilliseconds(5), $"95% took up to {times[190].TotalMilliseconds} ms.");
        TestContext.Current.TestOutputHelper?.WriteLine($"95% within {times[190].TotalMicroseconds} microseconds");
    }

    private static BillLineRequest RandomLine(Random random, TaxAuthority authority)
    {
        var quantity = random.Next(1, 20_000) / 1000m;
        var price = random.Amount(5_000);
        var amount = Money.Round(quantity * price).Amount;
        var discount = random.Next(3) == 0 ? Math.Round(amount * random.Next(0, 101) / 100m, 2, MidpointRounding.ToZero) : 0m;
        if (authority == Sindh) return Line(quantity, price, discount, random.Next(4) == 0 ? "exempt" : "standard");

        var category = random.Next(3) switch { 0 => "exempt", 1 => "goods", _ => "standard" };
        return Line(quantity, price, discount, category, (PriceBasis)random.Next(2));
    }
}
