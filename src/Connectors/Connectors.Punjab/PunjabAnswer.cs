using System.Text.Json;
using Engine.Contracts.Tax;

namespace Connectors.Punjab;

/// <summary>
/// Reads the authority's answer. Its document names only the code 100, for success. Any other code is a refusal, and an answer
/// without a code, or a success without a number, is uncertain.
/// </summary>
internal static class PunjabAnswer
{
    private const string Success = "100";
    private const string QrAddress = "https://reg.pra.punjab.gov.pk/IMSFiscalReport/SearchPOSInvoice_Report.aspx?PRAInvNo=";

    private static readonly TaxResult Unclear = new(TaxStatus.Uncertain, null, null, TaxReasons.AnswerUnclear);

    public static TaxResult Read(string text)
    {
        try
        {
            using var outer = JsonDocument.Parse(text);

            // The document shows the answer once as an object and once as text that holds the object.
            if (outer.RootElement.ValueKind != JsonValueKind.String) return Read(outer.RootElement);
            using var inner = JsonDocument.Parse(outer.RootElement.GetString()!);
            return Read(inner.RootElement);
        }
        catch (JsonException)
        {
            return Unclear;
        }
    }

    public static TaxResult Issue(string number) => new(TaxStatus.Issued, number, QrAddress + number, null);

    /// <summary>The examples of the authority have only digits, or digits with capital letters between them, such as 126983DJCN820607.</summary>
    public static bool IsTaxNumber(string? text) => text is { Length: >= 10 and <= 30 } && text.All(char.IsAsciiLetterOrDigit) && text.Any(char.IsAsciiDigit);

    private static TaxResult Read(JsonElement answer)
    {
        if (answer.ValueKind != JsonValueKind.Object || ReadText(answer, "Code") is not { Length: > 0 } code) return Unclear;

        var number = ReadText(answer, "InvoiceNumber");
        var hasNumber = IsTaxNumber(number);
        if (code == Success) return hasNumber ? Issue(number!) : Unclear;

        // A refusal with a number contradicts itself.
        if (hasNumber) return Unclear;
        var reasons = new[] { ReadText(answer, "Response"), ReadText(answer, "Errors") }.Where(r => !string.IsNullOrWhiteSpace(r)).ToArray();
        return new TaxResult(TaxStatus.Rejected, null, null, reasons.Length > 0 ? $"{string.Join(' ', reasons)} ({code})" : code);
    }

    private static string? ReadText(JsonElement answer, string name) => !answer.TryGetProperty(name, out var value) ? null : value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        _ => value.GetRawText(),
    };
}
