using Engine.Core.Amounts;

namespace Engine.Core.Tests.Amounts;

public sealed class MoneyTests
{
    [Fact]
    [Trait("Requirement", "DAT-1")]
    public void Refuses_more_than_two_decimal_places()
    {
        Assert.Equal(1.25m, new Money(1.25m).Amount);
        Assert.Equal(new Money(1.5m), new Money(1.500m));
        Refused.With("money.too-precise", () => _ = new Money(1.255m));
    }

    [Fact]
    public void Refuses_amounts_beyond_the_limit()
    {
        Assert.Equal(Money.Limit, new Money(Money.Limit).Amount);
        Assert.Equal(-Money.Limit, new Money(-Money.Limit).Amount);
        Refused.With("money.too-large", () => _ = new Money(Money.Limit) + new Money(0.01m));
        Refused.With("money.too-large", () => _ = new Money(-Money.Limit) - new Money(0.01m));
    }

    [Theory]
    [Trait("Requirement", "CAL-1")]
    [InlineData("0.005", "0.01")]
    [InlineData("-0.005", "-0.01")]
    [InlineData("2.345", "2.35")]
    [InlineData("2.3449999", "2.34")]
    [InlineData("0", "0.00")]
    public void Rounds_halves_away_from_zero(string exact, string rounded) =>
        Assert.Equal(rounded, Money.Round(decimal.Parse(exact, System.Globalization.CultureInfo.InvariantCulture)).ToString());

    [Fact]
    public void Adds_subtracts_and_compares()
    {
        Money two = new(2m), three = new(3m);
        Assert.Equal(new Money(5m), two + three);
        Assert.Equal(new Money(-1m), two - three);
        Assert.Equal(new Money(-2m), -two);
        Assert.Equal(new Money(5m), Money.Sum([two, three]));
        Assert.Equal(Money.Zero, Money.Sum([]));
        Assert.True(two < three && three > two && two <= three && three >= two);
        Assert.Equal([two, three], new[] { three, two }.Order());
    }

    [Fact]
    [Trait("Requirement", "DAT-1")]
    public void Money_and_quantity_do_not_mix()
    {
        var operators = typeof(Money).GetMethods().Concat(typeof(Quantity).GetMethods())
            .Where(m => m.Name.StartsWith("op_", StringComparison.Ordinal)).ToArray();

        Assert.NotEmpty(operators);
        Assert.All(operators, o => Assert.All(o.GetParameters(), p => Assert.Equal(o.DeclaringType, p.ParameterType)));
        Assert.DoesNotContain(operators, o => o.Name is "op_Implicit" or "op_Explicit");
    }
}
