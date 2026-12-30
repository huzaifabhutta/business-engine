using System.Globalization;
using System.Text.RegularExpressions;

namespace App.Desk.Words;

/// <summary>Amounts as people type them.</summary>
internal static partial class Amounts
{
    private const decimal PaisaInRupee = 100;

    /// <summary>Reads an amount such as "2,088" or "92.80". Null means that it is none.</summary>
    public static decimal? Read(string text)
    {
        var digits = text.Replace(",", string.Empty, StringComparison.Ordinal).Trim();
        return Amount().IsMatch(digits) ? decimal.Parse(digits, CultureInfo.InvariantCulture) : null;
    }

    /// <summary>The amount as someone would type it.</summary>
    public static string Write(decimal amount) => amount.ToString(decimal.Truncate(amount) == amount ? "0" : "0.00", CultureInfo.InvariantCulture);

    /// <summary>The first ones pay a paisa more if it cannot be divided, so together it is always exactly the total.</summary>
    public static decimal[] ShareEqually(decimal total, int count)
    {
        var paisa = (long)(total * PaisaInRupee);
        return [.. Enumerable.Range(0, count).Select(i => ((paisa / count) + (i < paisa % count ? 1 : 0)) / PaisaInRupee)];
    }

    // Not more digits than any bill has, so that no typing error becomes an overflow.
    [GeneratedRegex(@"^\d{1,12}(\.\d{1,2}0*)?$")]
    private static partial Regex Amount();
}
