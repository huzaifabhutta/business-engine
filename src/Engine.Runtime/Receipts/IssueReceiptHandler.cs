using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Reports;
using Engine.Runtime.Sales;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Receipts;

/// <summary>Carries out <see cref="IssueReceipt"/>.</summary>
public sealed class IssueReceiptHandler : CommandHandler<IssueReceipt, Receipt>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    public override string OtherPermission => EnginePermissions.Collect;

    /// <inheritdoc/>
    protected override async Task<Receipt> HandleAsync(
        IssueReceipt command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        // Only finished documents are in this store, so an unpaid or cancelled order can never have a receipt.
        var document = await transaction.Documents.FindAsync(command.DocumentId, cancel).ConfigureAwait(false)
            ?? throw new RefusedException("receipt.document-unknown", "Only a completed sale or return has a receipt.");
        var user = moment.Operator.UserId;
        var isOwn = document.OperatorId == user || await transaction.Invoices.WasPaidToAsync(command.DocumentId, user, cancel).ConfigureAwait(false);
        if (!isOwn) moment.Require(EnginePermissions.Sell);
        if (document.BusinessDate < moment.BusinessDate) moment.Require(EnginePermissions.OldReceipts);
        var tax = await transaction.Documents.FindTaxResultAsync(command.DocumentId, cancel).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Document {command.DocumentId} has no tax status.");

        var number = await transaction.Receipts.CountAsync(command.DocumentId, cancel).ConfigureAwait(false) + 1;
        await transaction.Receipts.AddAsync(command.DocumentId, number, command.Medium, moment.Stamp, cancel).ConfigureAwait(false);
        if (number > 1)
        {
            await ExceptionRecorder.AddAsync(
                ExceptionKind.DuplicateReceipt, Money.Zero, command.DocumentId, null, moment, transaction, cancel).ConfigureAwait(false);
        }

        var details = new { documentId = command.DocumentId, document.InvoiceNumber, copy = number, command.Medium };
        await transaction.Events.AddAsync("receipt.issued", moment, details, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "receipt.issued", command.DocumentId, details, cancel).ConfigureAwait(false);
        var notes = await moment.Modules.ReadNotesAsync(command.DocumentId, moment, transaction, cancel).ConfigureAwait(false);
        var receipt = await ReceiptBuilder.BuildAsync(
            document, tax, notes, new ReceiptCopy(number, moment.Time, moment.Operator.Name), transaction, cancel).ConfigureAwait(false);
        return isOwn && moment.Device.StationCode is null && Collecting.CanCollect(moment)
            ? receipt with { CounterId = (await Collecting.FindCounterAsync(transaction, cancel).ConfigureAwait(false))?.DeviceId } : receipt;
    }
}
