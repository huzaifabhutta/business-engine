using Engine.Contracts.Commands;

namespace Modules.Restaurant;

/// <summary>The names that people type.</summary>
internal static class Names
{
    private const int Longest = 60;

    /// <summary>Removes spaces around the name, and refuses an empty or very long one.</summary>
    public static string Clean(string name)
    {
        var clean = name.Trim();
        return clean.Length is > 0 and <= Longest
            ? clean
            : throw new CommandRefusedException("restaurant.name-invalid", $"Please give a name of at most {Longest} letters.");
    }

    public static bool AreSame(string one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);
}
