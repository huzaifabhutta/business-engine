using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace App.Screens;

/// <summary>The colours and sizes of the pages, for a program that shows the same things without a browser. There is only one place to change one.</summary>
public static partial class ScreenLook
{
    /// <summary>Everything in <c>look.css</c> by its name, without the two dashes.</summary>
    public static IReadOnlyDictionary<string, string> Values { get; } =
        Value().Matches(Encoding.UTF8.GetString(ScreenPages.Read("shared/look.css"))).ToFrozenDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value, StringComparer.Ordinal);

    /// <summary>Reads a colour.</summary>
    /// <param name="name">Its name, such as <c>ink</c>.</param>
    /// <returns>Red, green, blue, and how much of what is below it covers.</returns>
    /// <exception cref="ArgumentException">There is no such colour.</exception>
    public static (byte Red, byte Green, byte Blue, byte Cover) Colour(string name)
    {
        if (!Values.TryGetValue(name, out var value) || !Hex().IsMatch(value)) throw new ArgumentException($"look.css has no colour --{name}.", nameof(name));
        var parts = Convert.FromHexString(value.AsSpan(1));
        return (parts[0], parts[1], parts[2], parts.Length == 4 ? parts[3] : byte.MaxValue);
    }

    /// <summary>Reads a size.</summary>
    /// <param name="name">Its name, such as <c>gap</c>.</param>
    /// <returns>The size in pixels.</returns>
    /// <exception cref="ArgumentException">There is no such size.</exception>
    public static double Size(string name) =>
        Values.TryGetValue(name, out var value) && value.EndsWith("px", StringComparison.Ordinal)
            ? double.Parse(value.AsSpan(0, value.Length - 2), CultureInfo.InvariantCulture)
            : throw new ArgumentException($"look.css has no size --{name}.", nameof(name));

    [GeneratedRegex(@"^\s*--([a-z0-9-]+):\s*([^;]+);", RegexOptions.Multiline)]
    private static partial Regex Value();

    [GeneratedRegex("^#(?:[0-9a-f]{6}|[0-9a-f]{8})$")]
    private static partial Regex Hex();
}
