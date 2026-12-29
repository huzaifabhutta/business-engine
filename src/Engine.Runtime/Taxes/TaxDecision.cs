using Engine.Contracts.Tax;
using Engine.Core.Refusals;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Taxes;

/// <summary>What a person decides about an invoice that the program must not touch by itself any more.</summary>
/// <param name="DocumentId">The sale or credit note.</param>
/// <param name="Before">Where it stood.</param>
internal sealed record TaxDecision(Guid DocumentId, TaxResult Before)
{
    public static async Task<TaxDecision> FindAsync(Guid documentId, IEngineTransaction transaction, CancellationToken cancel)
    {
        var before = await transaction.Documents.FindTaxResultAsync(documentId, cancel).ConfigureAwait(false)
            ?? throw new RefusedException("tax.document-unknown", "Only a completed sale or return is sent to the tax authority.");
        return before.Status is TaxStatus.Rejected or TaxStatus.Uncertain ? new TaxDecision(documentId, before)
            : throw new RefusedException("tax.nothing-to-decide", "This invoice needs no decision. It has its number, needs none, or is still waiting to be sent.");
    }

    public async Task SaveAsync(string action, TaxResult result, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        await transaction.Documents.SetTaxResultAsync(DocumentId, result, cancel).ConfigureAwait(false);
        var (status, number) = (result.Status, result.TaxNumber);
        await transaction.Events.AddAsync("tax.result", moment, new { DocumentId, status, number }, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(
            moment.Context, action, DocumentId, new { before = Before.Status, reason = Before.Message, number }, cancel).ConfigureAwait(false);
    }
}
