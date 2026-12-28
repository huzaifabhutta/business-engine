using System.Globalization;
using Engine.Core.Refusals;

namespace Engine.Core.Taxes;

/// <summary>A tax rate in percent, from 0 to 100 with at most 2 decimal places.</summary>
public readonly record struct TaxRate
{
    /// <summary>Creates a rate.</summary>
    /// <param name="percent">For example 16 for 16%.</param>
    public TaxRate(decimal percent)
    {
        if (percent is < 0m or > 100m || decimal.Round(percent, 2) != percent)
            throw new RefusedException("tax.rate-invalid", FormattableString.Invariant($"{percent}% is not a valid tax rate."));
        Percent = percent;
    }

    /// <summary>For example 16 for 16%.</summary>
    public decimal Percent { get; }

    /// <summary>The rate as text, the same in every language.</summary>
    /// <returns>For example "16%".</returns>
    public override string ToString() => Percent.ToString("0.##", CultureInfo.InvariantCulture) + "%";
}
