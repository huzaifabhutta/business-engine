namespace Engine.Runtime.Labels;

/// <summary>Finds the word to show for an engine name.</summary>
public sealed class LabelBook
{
    /// <summary>Used when a language has no word of its own.</summary>
    public const string FallbackLanguage = "en";

    /// <summary>The engine's own words.</summary>
    public static LabelBook Standard { get; } = new(ReceiptLabels.Standard);

    private readonly Dictionary<(string EngineName, string Language), string> _texts = [];

    /// <summary>Creates a label book.</summary>
    /// <param name="labels">A later label replaces an earlier one, so put the modules' labels last.</param>
    public LabelBook(IEnumerable<Label> labels)
    {
        foreach (var label in labels) _texts[(label.EngineName, label.Language)] = label.Text;
    }

    /// <summary>Finds a word: in the language, else in English, else the engine name itself.</summary>
    /// <param name="engineName">For example "Item".</param>
    /// <param name="language">For example "ur".</param>
    /// <returns>The word to show.</returns>
    public string Find(string engineName, string language) =>
        _texts.GetValueOrDefault((engineName, language))
        ?? _texts.GetValueOrDefault((engineName, FallbackLanguage))
        ?? engineName;

    /// <summary>All words that are known, for screens.</summary>
    /// <param name="language">The language of the site.</param>
    /// <returns>The words, by engine name.</returns>
    public IReadOnlyDictionary<string, string> ForScreens(string language) =>
        _texts.Keys.Select(k => k.EngineName).Distinct().ToDictionary(name => name, name => Find(name, language));

    /// <summary>All words a receipt needs, to be saved with the sale.</summary>
    /// <param name="language">The language of the receipt.</param>
    /// <returns>The words, by engine name.</returns>
    public IReadOnlyDictionary<string, string> ForReceipt(string language) =>
        ReceiptLabels.Names.ToDictionary(name => name, name => Find(name, language));
}
