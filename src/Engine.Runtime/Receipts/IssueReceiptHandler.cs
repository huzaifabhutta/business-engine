using Engine.Contracts.Commands;
using Engine.Contracts.Receipts;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Receipts;

/// <summary>Carries out <see cref="IssueReceipt"/>.</summary>
/// <param name="time">The clock.</param>
public sealed class IssueReceiptHandler(TimeProvider time) : CommandHandler<IssueReceipt, Receipt>
{
    /// <inheritdoc/>
    protected override async Task<Receipt> HandleAsync(
        IssueReceipt command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        // Only finished documents are in this store, so an unpaid or cancelled order can never have a receipt.
        var document = await transaction.Documents.FindAsync(command.DocumentId, cancel).ConfigureAwait(false)
            ?? throw new RefusedException("receipt.document-unknown", "Only a completed sale or return has a receipt.");
        var tax = await transaction.Documents.FindTaxResultAsync(command.DocumentId, cancel).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Document {command.DocumentId} has no tax status.");

        var moment = await SiteMoment.ReadAsync(time, context, transaction, cancel).ConfigureAwait(false);
        var number = await transaction.Receipts.CountAsync(command.DocumentId, cancel).ConfigureAwait(false) + 1;
        await transaction.Receipts.AddAsync(command.DocumentId, number, command.Medium, moment.Stamp, cancel).ConfigureAwait(false);

        var details = new { documentId = command.DocumentId, document.InvoiceNumber, copy = number, command.Medium };
        await transaction.Events.AddAsync("receipt.issued", moment, details, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(context, "receipt.issued", command.DocumentId, details, cancel).ConfigureAwait(false);
        return ReceiptBuilder.Build(document, tax, [], new ReceiptCopy(number, moment.Time, moment.Operator.Name));
    }
}
