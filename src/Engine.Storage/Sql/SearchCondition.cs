using Engine.Runtime.Items;

namespace Engine.Storage.Sql;

/// <summary>Finds rows whose search text has every typed word.</summary>
/// <param name="Sql">To be added to a condition. Empty when nothing was typed.</param>
/// <param name="Values">The words, which are never part of the SQL.</param>
internal sealed record SearchCondition(string Sql, IReadOnlyList<(string, object?)> Values)
{
    public static SearchCondition From(string text)
    {
        var words = SearchText.From(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);

        // Only the numbered parameter names are put into the text. The words themselves are parameters.
        return new(
            string.Concat(words.Select((_, i) => $" AND search_text LIKE @word{i} ESCAPE '!'")),
            [.. words.Select((w, i) => ($"word{i}", (object?)$"%{Escape(w)}%"))]);
    }

    /// <summary>A typed % or _ means itself, not "anything".</summary>
    private static string Escape(string word) => word
        .Replace("!", "!!", StringComparison.Ordinal).Replace("%", "!%", StringComparison.Ordinal).Replace("_", "!_", StringComparison.Ordinal);
}
