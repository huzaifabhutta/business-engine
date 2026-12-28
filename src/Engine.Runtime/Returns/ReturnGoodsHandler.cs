using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Core.Amounts;
using Engine.Core.Refusals;
using Engine.Core.Returns;
using Engine.Core.Taxes;
using Engine.Runtime.Commands;
using Engine.Runtime.Documents;
using Engine.Runtime.Reports;
using Engine.Runtime.Sales;
using Engine.Runtime.Settings;
using Engine.Runtime.Stock;
using Engine.Runtime.Storage;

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
        var sale = await CheckAsync(draft, transaction, cancel).ConfigureAwait(false);

        var returned = await transaction.Documents.CountReturnedAsync(sale.DocumentId, cancel).ConfigureAwait(false);
        var lines = draft.Lines.Select(l => CreateLine(l, sale, returned)).ToArray();
        var number = await InvoiceNumbers.NextAsync(moment, transaction, cancel).ConfigureAwait(false);
        var note = CreateDocument(draft, sale, lines, number, moment);

        await recorder.RecordAsync(note, transaction, cancel).ConfigureAwait(false);
        await ExceptionRecorder.AddAsync(ExceptionKind.Return, note.Total, note.DocumentId, draft.Reason, moment, transaction, cancel).ConfigureAwait(false);
        await transaction.Documents.SetTaxResultAsync(
            note.DocumentId, new TaxResult(TaxStatus.NotRequired, null, null, null), cancel).ConfigureAwait(false);

        var debtor = await transaction.Customers.FindDebtorAsync(sale.DocumentId, cancel).ConfigureAwait(false);
        await PaymentPoster.PostAsync(
            note.DocumentId, DocumentKind.CreditNote, draft.Refunds, moment.Drawer, debtor, moment.Stamp, transaction, cancel).ConfigureAwait(false);
        await PutBackInStockAsync(draft, note, moment, transaction, cancel).ConfigureAwait(false);

        await transaction.Audit.AddAsync(
            moment.Context, "sale.returned", note.DocumentId,
            new { note.InvoiceNumber, original = sale.InvoiceNumber, note.Total, draft.Reason }, cancel).ConfigureAwait(false);
        return new CompletedSale(note.DocumentId, number, note.Net.Amount, note.Tax.Amount, note.Total.Amount);
    }

    private static async Task<FinishedDocument> CheckAsync(ReturnDraft draft, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(draft.Reason)) throw new RefusedException("return.reason-missing", "Please give a reason.");
        if (draft.Lines.DistinctBy(l => l.SaleLineId).Count() != draft.Lines.Count)
            throw new RefusedException("return.line-repeated", "The same line is returned twice.");
        if (await transaction.Documents.FindAsync(draft.ReturnId, cancel).ConfigureAwait(false) is not null)
            throw new RefusedException("return.exists", "This return was already made.");

        var sale = await transaction.Documents.FindAsync(draft.SaleId, cancel).ConfigureAwait(false);
        return sale is { Kind: DocumentKind.Sale } ? sale : throw new RefusedException("return.sale-unknown", "The original sale was not found.");
    }

    private FinishedLine CreateLine(ReturnLine line, FinishedDocument sale, IReadOnlyDictionary<Guid, Quantity> returned)
    {
        var sold = sale.Lines.FirstOrDefault(l => l.LineId == line.SaleLineId)
            ?? throw new RefusedException("return.line-unknown", "The original sale does not have this line.");
        var part = ReturnCalculator.Calculate(
            new SoldLine(sold.Name, sold.Quantity, sold.Discount, sold.Net, sold.Tax),
            returned.GetValueOrDefault(sold.LineId, Quantity.Zero), new Quantity(line.Quantity));
        return sold with
        {
            LineId = ids.Create(),
            OriginalLineId = sold.LineId,
            Quantity = part.Quantity,
            Discount = part.Discount,
            Net = part.Net,
            Tax = part.Tax,
        };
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
