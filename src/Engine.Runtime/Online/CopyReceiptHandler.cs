using Engine.Contracts.Receipts;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Receipts;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Carries out <see cref="CopyReceipt"/>.</summary>
public sealed class CopyReceiptHandler : CommandHandler<CopyReceipt, Receipt>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.OldReceipts;

    /// <inheritdoc/>
    protected override async Task<Receipt> HandleAsync(
        CopyReceipt command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var document = await transaction.Documents.FindAsync(command.DocumentId, cancel).ConfigureAwait(false)
            ?? throw Unknown();

        // Another site of the same business can belong to somebody else.
        if (document.SiteId != moment.Context.SiteId) throw Unknown();
        var tax = await transaction.Documents.FindTaxResultAsync(command.DocumentId, cancel).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Document {command.DocumentId} has no tax status.");

        // The site may have given out the original without having told the cloud yet, so that one always counts.
        var number = Math.Max(await transaction.Receipts.CountAsync(command.DocumentId, cancel).ConfigureAwait(false), 1)
            + await transaction.Receipts.CountOnlineAsync(command.DocumentId, cancel).ConfigureAwait(false) + 1;
        await transaction.Receipts.AddOnlineAsync(command.DocumentId, moment.Stamp, moment.Operator.Name, cancel).ConfigureAwait(false);
        var details = new { documentId = command.DocumentId, document.InvoiceNumber, copy = number };
        await transaction.Events.AddAsync("receipt.copied-online", moment, details, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "receipt.copied-online", command.DocumentId, details, cancel).ConfigureAwait(false);
        var notes = await moment.Modules.ReadNotesAsync(command.DocumentId, moment, transaction, cancel).ConfigureAwait(false);
        return await ReceiptBuilder.BuildAsync(
            document, tax, notes, new ReceiptCopy(number, moment.Time, moment.Operator.Name), transaction, cancel).ConfigureAwait(false);
    }

    private static RefusedException Unknown() => new("receipt.document-unknown", "Only a completed sale or return has a receipt.");
}
