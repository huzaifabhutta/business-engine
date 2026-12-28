using Engine.Core.Amounts;
using Engine.Core.Refusals;

namespace Engine.Core.Returns;

/// <summary>Calculates returns from the original sale, never from today's prices or rates.</summary>
public static class ReturnCalculator
{
    /// <summary>Works out what to give back for one line.</summary>
    /// <param name="sold">The line as it was sold.</param>
    /// <param name="alreadyReturned">How many were returned before.</param>
    /// <param name="returning">How many are returned now.</param>
    /// <returns>The amounts to give back.</returns>
    public static ReturnedLine Calculate(SoldLine sold, Quantity alreadyReturned, Quantity returning)
    {
        if (returning <= Quantity.Zero)
            throw new RefusedException("return.quantity-invalid", $"The returned quantity of {sold.Name} must be more than zero.");

        var left = sold.Quantity - alreadyReturned;
        if (returning > left)
            throw new RefusedException("return.too-much", $"Only {left} of {sold.Name} can still be returned, not {returning}.");

        return new ReturnedLine(returning, PartOf(sold.Discount), PartOf(sold.Net), PartOf(sold.Tax));

        // The difference between two running totals, so that all parts together are exactly the original amount.
        Money PartOf(Money amount) => RunningTotal(amount, alreadyReturned + returning) - RunningTotal(amount, alreadyReturned);

        Money RunningTotal(Money amount, Quantity returned) =>
            Money.Round(amount.Amount * returned.Value / sold.Quantity.Value);
    }
}
