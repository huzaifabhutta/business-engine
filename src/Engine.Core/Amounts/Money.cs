using System.Globalization;
using Engine.Core.Refusals;

namespace Engine.Core.Amounts;

/// <summary>An exact amount in rupees with at most 2 decimal places. May be negative.</summary>
public readonly record struct Money : IComparable<Money>
{
    /// <summary>The largest amount, up to which every calculation stays exact.</summary>
    public const decimal Limit = 999_999_999_999.99m;

    /// <summary>Creates an exact amount. Refuses more than 2 decimal places instead of rounding silently.</summary>
    /// <param name="amount">The amount in rupees.</param>
    public Money(decimal amount)
    {
        if (decimal.Round(amount, 2) != amount)
            throw new RefusedException("money.too-precise", Invariant($"{amount} has more than 2 decimal places."));
        if (Math.Abs(amount) > Limit)
            throw new RefusedException("money.too-large", Invariant($"{amount} is larger than an amount can be."));
        Amount = amount;
    }

    /// <summary>No money.</summary>
    public static Money Zero => default;

    /// <summary>The amount in rupees.</summary>
    public decimal Amount { get; }

    /// <summary>Rounds to 2 decimal places, halves away from zero. The only place where money is rounded.</summary>
    /// <param name="amount">The exact result of a calculation.</param>
    /// <returns>The rounded amount.</returns>
    public static Money Round(decimal amount) => new(Math.Round(amount, 2, MidpointRounding.AwayFromZero));

    /// <summary>Adds up amounts.</summary>
    /// <param name="amounts">The amounts.</param>
    /// <returns>The total.</returns>
    public static Money Sum(IEnumerable<Money> amounts) => new(amounts.Sum(a => a.Amount));

    /// <inheritdoc/>
    public int CompareTo(Money other) => Amount.CompareTo(other.Amount);

    /// <summary>The amount with 2 decimal places, the same in every language.</summary>
    /// <returns>For example "1900.00".</returns>
    public override string ToString() => Amount.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>Adds two amounts.</summary>
    public static Money operator +(Money left, Money right) => new(left.Amount + right.Amount);

    /// <summary>Subtracts an amount.</summary>
    public static Money operator -(Money left, Money right) => new(left.Amount - right.Amount);

    /// <summary>Turns income into cost, or the other way round.</summary>
    public static Money operator -(Money value) => new(-value.Amount);

    /// <summary>Compares two amounts.</summary>
    public static bool operator <(Money left, Money right) => left.Amount < right.Amount;

    /// <summary>Compares two amounts.</summary>
    public static bool operator >(Money left, Money right) => left.Amount > right.Amount;

    /// <summary>Compares two amounts.</summary>
    public static bool operator <=(Money left, Money right) => left.Amount <= right.Amount;

    /// <summary>Compares two amounts.</summary>
    public static bool operator >=(Money left, Money right) => left.Amount >= right.Amount;

    private static string Invariant(FormattableString text) => FormattableString.Invariant(text);
}
