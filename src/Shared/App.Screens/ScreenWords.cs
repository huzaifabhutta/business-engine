using System.Collections.Frozen;
using System.Text;
using System.Text.Json;

namespace App.Screens;

/// <summary>Every word of the pages, for a program that shows the same things without a browser. There is only one place to change a word.</summary>
public static class ScreenWords
{
    private const string File = "words.js";
    private static readonly JsonDocumentOptions Tolerant = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    /// <summary>The words that every kind of business uses, by their name, in English and Urdu.</summary>
    public static IReadOnlyDictionary<string, ScreenWord> All { get; } =
        Read(ScreenPages.Read($"shared/{File}"), "const words = {").ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>The words of one kind of business. Some of them replace a shared one.</summary>
    /// <param name="business">Its pages.</param>
    /// <returns>The words by their name.</returns>
    public static IReadOnlyDictionary<string, ScreenWord> Of(BusinessPages business)
    {
        var file = business.Read(File);
        return Read(file, "addWords({").Concat(Read(file, "adaptWords({")).ToFrozenDictionary(StringComparer.Ordinal);
    }

    // The words stand in the page as they would in a JSON file, only with remarks between them.
    private static List<KeyValuePair<string, ScreenWord>> Read(byte[] file, string start)
    {
        var text = Encoding.UTF8.GetString(file);
        var from = text.IndexOf(start, StringComparison.Ordinal);
        if (from < 0) return [];
        from += start.Length - 1;
        using var words = JsonDocument.Parse(text[from..(text.IndexOf("\n}", from, StringComparison.Ordinal) + 2)], Tolerant);
        return [.. words.RootElement.EnumerateObject().Select(w => new KeyValuePair<string, ScreenWord>(w.Name, new(w.Value[0].GetString()!, w.Value[1].GetString()!)))];
    }
}
