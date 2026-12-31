using Engine.Runtime.Labels;
using Engine.Runtime.Settings;

namespace Engine.Runtime.Receipts;

/// <summary>The words that are saved with a document, so that a copy still says the same years later.</summary>
internal static class ReceiptWords
{
    /// <summary>Those of the language, and the closing line of the business.</summary>
    public static IReadOnlyDictionary<string, string> Of(SiteMoment moment)
    {
        var words = moment.Modules.Labels.ForReceipt(moment.Settings.Language);
        return moment.Settings.Receipt?.ClosingLine is { } line ? new Dictionary<string, string>(words) { [ReceiptLabels.Closing] = line } : words;
    }
}
