using Engine.Contracts.Sales;
using Engine.Contracts.Tax;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Runtime.Documents;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Taxes;

/// <summary>Puts together what a tax authority needs to know about a finished document.</summary>
internal static class TaxDocumentBuilder
{
    public static async Task<TaxDocument> BuildAsync(
        Guid documentId, string registration, SiteSettings settings, TaxSubmission submission, IEngineTransaction transaction, CancellationToken cancel)
    {
        var document = await FindAsync(documentId, transaction, cancel).ConfigureAwait(false);
        var original = document.OriginalDocumentId is { } id ? await FindAsync(id, transaction, cancel).ConfigureAwait(false) : null;
        var lines = new List<TaxDocumentLine>();
        foreach (var line in document.Lines)
        {
            var item = await transaction.Items.FindAsync(line.ItemId, cancel).ConfigureAwait(false);
            lines.Add(Describe(line, item?.Code ?? string.Empty, submission.Classifications.GetValueOrDefault(line.TaxCategory)));
        }

        return new TaxDocument(
            document.Kind, document.InvoiceNumber, original?.InvoiceNumber, TimeZoneInfo.ConvertTime(document.CompletedAt, settings.ToBusinessDay().TimeZone),
            registration, document.IsTestMode, lines, [.. document.Payments.Select(p => new Payment(p.Method, p.Amount.Amount, p.Reference))]);
    }

    /// <summary>A discount on a price that includes tax includes tax as well. That part is taken out, so that the amounts add up.</summary>
    private static TaxDocumentLine Describe(FinishedLine line, string code, string? classification)
    {
        var discount = line.PriceBasis == PriceBasis.IncludesTax
            ? Money.Round(line.Discount.Amount * 100m / (100m + line.TaxRate.Percent)) : line.Discount;
        return new TaxDocumentLine(
            code, line.Name, classification, line.Quantity.Value, line.TaxRate.Percent, (line.Net + discount).Amount, discount.Amount, line.Tax.Amount, line.Total.Amount);
    }

    private static async Task<FinishedDocument> FindAsync(Guid documentId, IEngineTransaction transaction, CancellationToken cancel) =>
        await transaction.Documents.FindAsync(documentId, cancel).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Document {documentId} is missing.");
}
