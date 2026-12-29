using Engine.Core.Amounts;
using Engine.Core.Refusals;

namespace Engine.Core.Settlements;

/// <summary>What a bank, wallet or card company keeps, and how long it takes.</summary>
public sealed record SettlementTerms
{
    /// <summary>Creates terms.</summary>
    /// <param name="startsOn">The first day of the sales they count for.</param>
    /// <param name="feePercent">The part of the amount that is kept, with the tax on the fee.</param>
    /// <param name="fixedFee">What is kept of each payment besides.</param>
    /// <param name="normalDays">After how many days the money is there at the latest.</param>
    public SettlementTerms(DateOnly startsOn, decimal feePercent, Money fixedFee, int normalDays)
    {
        if (feePercent is < 0 or > 50 || decimal.Round(feePercent, 4) != feePercent)
            throw new RefusedException("settlement.fee-invalid", "The fee must be between 0 and 50 percent, with at most 4 decimal places.");
        if (fixedFee < Money.Zero) throw new RefusedException("settlement.fee-invalid", "The fixed fee is below zero.");
        if (normalDays is < 0 or > SettlementMatcher.Reach)
            throw new RefusedException("settlement.days-invalid", $"The normal number of days must be between 0 and {SettlementMatcher.Reach}.");
        (StartsOn, FeePercent, FixedFee, NormalDays) = (startsOn, feePercent, fixedFee, normalDays);
    }

    /// <summary>What counts until someone enters terms.</summary>
    public static SettlementTerms Usual { get; } = new(DateOnly.MinValue, 0, Money.Zero, 3);

    /// <summary>The first day of the sales they count for.</summary>
    public DateOnly StartsOn { get; }

    /// <summary>The part of the amount that is kept.</summary>
    public decimal FeePercent { get; }

    /// <summary>What is kept of each payment besides.</summary>
    public Money FixedFee { get; }

    /// <summary>After how many days the money is there at the latest.</summary>
    public int NormalDays { get; }

    /// <summary>The amounts that can arrive for a payment: all of it, or all minus the fee. Nobody knows how the other side rounds the fee.</summary>
    /// <param name="paid">What the customer paid, or got back.</param>
    /// <returns>Each amount once.</returns>
    public IReadOnlyCollection<Money> AcceptedFor(Money paid)
    {
        var size = Math.Abs(paid.Amount);
        var left = size - (size * FeePercent / 100) - FixedFee.Amount;
        if (left <= 0) return [paid];

        var down = decimal.Floor(left * 100) / 100;
        var up = decimal.Ceiling(left * 100) / 100;
        if (down == size) return [paid];
        return down == up ? [paid, Signed(down)] : [paid, Signed(down), Signed(up)];

        Money Signed(decimal amount) => new(paid < Money.Zero ? -amount : amount);
    }
}
