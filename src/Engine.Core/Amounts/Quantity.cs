using System.Globalization;
using Engine.Core.Refusals;

namespace Engine.Core.Amounts;

/// <summary>An exact quantity with at most 3 decimal places, so that 0.250 kg works. May be negative.</summary>
public readonly record struct Quantity : IComparable<Quantity>
{
    /// <summary>The largest quantity, up to which every calculation stays exact.</summary>
    public const decimal Limit = 999_999_999.999m;

    /// <summary>Creates an exact quantity. Refuses more than 3 decimal places instead of rounding silently.</summary>
    /// <param name="value">How many, or how much.</param>
    public Quantity(decimal value)
    {
        if (decimal.Round(value, 3) != value)
            throw new RefusedException("quantity.too-precise", FormattableString.Invariant($"{value} has more than 3 decimal places."));
        if (Math.Abs(value) > Limit)
            throw new RefusedException("quantity.too-large", FormattableString.Invariant($"{value} is larger than a quantity can be."));
        Value = value;
    }

    /// <summary>Nothing.</summary>
    public static Quantity Zero => default;

    /// <summary>How many, or how much.</summary>
    public decimal Value { get; }

    /// <inheritdoc/>
    public int CompareTo(Quantity other) => Value.CompareTo(other.Value);

    /// <summary>The quantity without needless zeros, the same in every language.</summary>
    /// <returns>For example "0.25".</returns>
    public override string ToString() => Value.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Adds two quantities.</summary>
    public static Quantity operator +(Quantity left, Quantity right) => new(left.Value + right.Value);

    /// <summary>Subtracts a quantity.</summary>
    public static Quantity operator -(Quantity left, Quantity right) => new(left.Value - right.Value);

    /// <summary>Turns goods in into goods out, or the other way round.</summary>
    public static Quantity operator -(Quantity value) => new(-value.Value);

    /// <summary>Compares two quantities.</summary>
    public static bool operator <(Quantity left, Quantity right) => left.Value < right.Value;

    /// <summary>Compares two quantities.</summary>
    public static bool operator >(Quantity left, Quantity right) => left.Value > right.Value;

    /// <summary>Compares two quantities.</summary>
    public static bool operator <=(Quantity left, Quantity right) => left.Value <= right.Value;

    /// <summary>Compares two quantities.</summary>
    public static bool operator >=(Quantity left, Quantity right) => left.Value >= right.Value;
}
