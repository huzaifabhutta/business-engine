using Engine.Core.Amounts;
using Engine.Core.Returns;

namespace Engine.Core.Tests.Returns;

public sealed class ReturnCalculatorTests
{
    private static readonly SoldLine ThreeForTen = new("Item", new Quantity(3), new Money(1), new Money(10), new Money(1.60m));

    [Fact]
    [Trait("Requirement", "CAL-10")]
    public void Single_returns_add_up_to_the_original()
    {
        var parts = Enumerable.Range(0, 3)
            .Select(i => ReturnCalculator.Calculate(ThreeForTen, new Quantity(i), new Quantity(1))).ToArray();

        Assert.Equal(["3.33", "3.34", "3.33"], parts.Select(p => p.Net.ToString()));
        Assert.Equal(["0.53", "0.54", "0.53"], parts.Select(p => p.Tax.ToString()));
        Assert.Equal(new Money(11.60m), Money.Sum(parts.Select(p => p.Total)));
    }

    [Fact]
    [Trait("Requirement", "CAL-10")]
    public void Any_sequence_of_returns_adds_up_to_the_original() => RandomCases.Run(100_000, random =>
    {
        var thousandths = random.Next(1, 20_000);
        var sold = new SoldLine(
            "Item", new Quantity(thousandths / 1000m), new Money(random.Amount(500)), new Money(random.Amount(50_000)), new Money(random.Amount(8_000)));

        Quantity returned = Quantity.Zero;
        Money discount = Money.Zero, net = Money.Zero, tax = Money.Zero;
        while (returned < sold.Quantity)
        {
            var left = (int)((sold.Quantity - returned).Value * 1000m);
            var part = ReturnCalculator.Calculate(sold, returned, new Quantity(random.Next(1, left + 1) / 1000m));
            Assert.True(part.Net >= Money.Zero && part.Tax >= Money.Zero && part.Discount >= Money.Zero);
            returned += part.Quantity;
            discount += part.Discount;
            net += part.Net;
            tax += part.Tax;
        }

        Assert.Equal((sold.Discount, sold.Net, sold.Tax), (discount, net, tax));
    });

    [Fact]
    public void Returning_more_than_is_left_is_refused()
    {
        Refused.With("return.too-much", () => Return(0, 3.001m));
        var message = Refused.With("return.too-much", () => Return(2, 2));
        Assert.Equal("Only 1 of Item can still be returned, not 2.", message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Returning_nothing_is_refused(int quantity) => Refused.With("return.quantity-invalid", () => Return(0, quantity));

    private static ReturnedLine Return(decimal before, decimal now) =>
        ReturnCalculator.Calculate(ThreeForTen, new Quantity(before), new Quantity(now));
}
