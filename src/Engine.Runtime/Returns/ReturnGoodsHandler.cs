using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Commands;
using Engine.Runtime.Documents;
using Engine.Runtime.Reports;
using Engine.Runtime.Sales;
using Engine.Runtime.Settings;
using Engine.Runtime.Stock;
using Engine.Runtime.Storage;
using Engine.Runtime.Taxes;

namespace Engine.Runtime.Returns;

/// <summary>Carries out <see cref="ReturnGoods"/>.</summary>
/// <param name="ids">Gives new IDs.</param>
/// <param name="recorder">Saves documents with their events.</param>
public sealed class ReturnGoodsHandler(IIdSource ids, DocumentRecorder recorder)
    : CommandHandler<ReturnGoods, CompletedSale>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Return;

    /// <inheritdoc/>
    protected override async Task<CompletedSale> HandleAsync(
        ReturnGoods command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var draft = command.Return;
        await CheckAsync(draft, transaction, cancel).ConfigureAwait(false);
        var (sale, returned) = await ReturnedLines.CalculateAsync(draft.SaleId, draft.Lines, transaction, cancel).ConfigureAwait(false);
        if (sale.IsTestMode != (moment.Settings.Mode == OperatingMode.Test))
            throw new RefusedException("return.other-mode", "A sale made for testing and a real one cannot be mixed.");

        var lines = returned.Select(l => l with { LineId = ids.Create(), OriginalLineId = l.LineId }).ToArray();
        var number = await InvoiceNumbers.NextAsync(moment, transaction, cancel).ConfigureAwait(false);
        var note = CreateDocument(draft, sale, lines, number, moment);

        await recorder.RecordAsync(note, transaction, cancel).ConfigureAwait(false);
        await ExceptionRecorder.AddAsync(ExceptionKind.Return, note.Total, note.DocumentId, draft.Reason, moment, transaction, cancel).ConfigureAwait(false);
        await TaxQueue.AddReturnAsync(note, sale.DocumentId, moment, transaction, cancel).ConfigureAwait(false);

        var debtor = await transaction.Customers.FindDebtorAsync(sale.DocumentId, cancel).ConfigureAwait(false);
        await PaymentPoster.PostAsync(
            note.DocumentId, DocumentKind.CreditNote, draft.Refunds, moment.Drawer, debtor, moment.Stamp, transaction, cancel).ConfigureAwait(false);
        await PutBackInStockAsync(draft, note, moment, transaction, cancel).ConfigureAwait(false);

        await transaction.Audit.AddAsync(
            moment.Context, "sale.returned", note.DocumentId,
            new { note.InvoiceNumber, original = sale.InvoiceNumber, note.Total, draft.Reason }, cancel).ConfigureAwait(false);
        return new CompletedSale(note.DocumentId, number, note.Net.Amount, note.Tax.Amount, note.Total.Amount);
    }

    private static async Task CheckAsync(ReturnDraft draft, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(draft.Reason)) throw new RefusedException("return.reason-missing", "Please give a reason.");
        if (await transaction.Documents.FindAsync(draft.ReturnId, cancel).ConfigureAwait(false) is not null)
            throw new RefusedException("return.exists", "This return was already made.");
    }

    private static FinishedDocument CreateDocument(
        ReturnDraft draft, FinishedDocument sale, FinishedLine[] lines, string number, SiteMoment moment)
    {
        var settings = moment.Settings;
        return new FinishedDocument(lines, [.. draft.Refunds.Select(p => new FinishedPayment(p.Method, new Money(p.Amount), p.Reference))])
        {
            DocumentId = draft.ReturnId,
            Kind = DocumentKind.CreditNote,
            OriginalDocumentId = sale.DocumentId,
            OrderId = sale.OrderId,
            SiteId = moment.Context.SiteId,
            OperatorId = moment.Operator.UserId,
            InvoiceNumber = number,
            CompletedAt = moment.Time,
            BusinessDate = moment.BusinessDate,
            Header = new ReceiptHeader(settings.BusinessName, settings.SiteName, settings.Address, settings.TaxRegistration, moment.Operator.Name),
            IsTestMode = settings.Mode == OperatingMode.Test,
            DiscountBasis = sale.DiscountBasis,
            Language = settings.Language,
            Labels = moment.Modules.Labels.ForReceipt(settings.Language),
        };
    }

    /// <summary>Only what the sale took out can come back in, so items without stock are skipped.</summary>
    private static async Task PutBackInStockAsync(
        ReturnDraft draft, FinishedDocument note, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        foreach (var (line, asked) in note.Lines.Zip(draft.Lines))
        {
            var item = await transaction.Items.FindAsync(line.ItemId, cancel).ConfigureAwait(false);
            if (!asked.IsBackInStock || item is not { IsStockTracked: true }) continue;
            var entry = new StockEntry(
                line.ItemId, line.VariantId, line.StockTag, StockEntry.MainLocation, line.Quantity, StockEntryKind.Return, null, note.DocumentId, moment.Stamp);
            await transaction.Stock.AddAsync(entry, cancel).ConfigureAwait(false);
        }
    }
}
