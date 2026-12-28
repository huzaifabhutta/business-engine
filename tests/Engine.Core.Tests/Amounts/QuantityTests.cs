using Engine.Core.Amounts;

namespace Engine.Core.Tests.Amounts;

public sealed class QuantityTests
{
    [Fact]
    [Trait("Requirement", "DAT-1")]
    public void Refuses_more_than_three_decimal_places_or_too_much()
    {
        Assert.Equal("0.25", new Quantity(0.250m).ToString());
        Refused.With("quantity.too-precise", () => _ = new Quantity(0.2505m));
        Refused.With("quantity.too-large", () => _ = new Quantity(Quantity.Limit) + new Quantity(0.001m));
    }

    [Fact]
    public void Adds_subtracts_and_compares()
    {
        Quantity half = new(0.5m), one = new(1m);
        Assert.Equal(new Quantity(1.5m), half + one);
        Assert.Equal(new Quantity(-0.5m), half - one);
        Assert.Equal(new Quantity(-1m), -one);
        Assert.Equal(one, one + Quantity.Zero);
        Assert.True(half < one && one > half && half <= one && one >= half);
        Assert.Equal([half, one], new[] { one, half }.Order());
    }
}
