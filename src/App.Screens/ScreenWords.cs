using System.Collections.Frozen;
using System.Text;
using System.Text.Json;

namespace App.Screens;

/// <summary>Every word of the pages, for a program that shows the same things without a browser. There is only one place to change a word.</summary>
public static class ScreenWords
{
    private static readonly JsonDocumentOptions Tolerant = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    /// <summary>The words by their name, in English and Urdu.</summary>
    public static IReadOnlyDictionary<string, ScreenWord> All { get; } =
        new[] { ("shared/words.js", "const words = {"), ("businesses/restaurant/words.js", "addWords({") }.SelectMany(f => Read(f.Item1, f.Item2))
            .ToFrozenDictionary(StringComparer.Ordinal);

    // The words stand in the page as they would in a JSON file, only with remarks between them.
    private static IEnumerable<KeyValuePair<string, ScreenWord>> Read(string file, string start)
    {
        var text = Encoding.UTF8.GetString(ScreenPages.Read(file));
        var from = text.IndexOf(start, StringComparison.Ordinal) + start.Length - 1;
        var to = text.IndexOf("\n}", from, StringComparison.Ordinal) + 2;
        using var words = JsonDocument.Parse(text[from..to], Tolerant);
        foreach (var word in words.RootElement.EnumerateObject()) yield return new(word.Name, new ScreenWord(word.Value[0].GetString()!, word.Value[1].GetString()!));
    }
}
