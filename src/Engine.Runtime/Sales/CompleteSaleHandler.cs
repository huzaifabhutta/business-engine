using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Commands;
using Engine.Runtime.Documents;
using Engine.Runtime.Items;
using Engine.Runtime.Orders;
using Engine.Runtime.Settings;
using Engine.Runtime.Stock;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Sales;

/// <summary>Carries out <see cref="CompleteSale"/>: the document, payments, cash and stock are saved together.</summary>
/// <param name="recorder">Saves documents with their events.</param>
public sealed class CompleteSaleHandler(DocumentRecorder recorder) : CommandHandler<CompleteSale, CompletedSale>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<CompletedSale> HandleAsync(
        CompleteSale command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var sale = command.Sale;
        if (await transaction.Documents.FindAsync(sale.SaleId, cancel).ConfigureAwait(false) is { } earlier)
            throw new RefusedException("sale.exists", $"This sale was already completed as {earlier.InvoiceNumber}.");
        var order = sale.OrderId is { } orderId ? await OrderPayment.CheckAsync(sale, orderId, transaction, cancel).ConfigureAwait(false) : null;

        foreach (var line in sale.Lines) moment.Modules.CheckAttributes(line.Attributes);
        var items = await SoldItems.FindAsync(sale.Lines, transaction, cancel).ConfigureAwait(false);
        var bill = Calculate(sale, items, moment);
        var discounts = Discounts.Of(sale, items, bill);
        discounts.CheckLimit(moment);
        await moment.Modules.CheckSaleAsync(sale, moment, transaction, cancel).ConfigureAwait(false);
        var number = await InvoiceNumbers.NextAsync(moment, transaction, cancel).ConfigureAwait(false);
        var document = CreateDocument(sale, items, bill, number, moment);

        await recorder.RecordAsync(document, transaction, cancel).ConfigureAwait(false);
        await discounts.RecordAsync(sale.SaleId, moment, transaction, cancel).ConfigureAwait(false);
        await transaction.Documents.SetTaxResultAsync(
            document.DocumentId, new TaxResult(TaxStatus.NotRequired, null, null, null), cancel).ConfigureAwait(false);

        var payments = order is null ? sale.Payments : OrderPayment.NewPayments(sale, order);
        await PaymentPoster.PostAsync(
            document.DocumentId, DocumentKind.Sale, payments, order?.CashHolderId ?? moment.Drawer, sale.ContactId, moment.Stamp, transaction, cancel)
            .ConfigureAwait(false);
        if (order is not null) await OrderPayment.FinishAsync(order, sale.SaleId, moment, transaction, cancel).ConfigureAwait(false);
        await TakeFromStockAsync(document, items, moment.Stamp, transaction, cancel).ConfigureAwait(false);

        await transaction.Audit.AddAsync(
            moment.Context, "sale.completed", document.DocumentId,
            new { document.InvoiceNumber, document.Discount, document.Net, document.Tax, document.Total }, cancel).ConfigureAwait(false);
        return new CompletedSale(document.DocumentId, number, document.Net.Amount, document.Tax.Amount, document.Total.Amount);
    }

    private static Bill Calculate(SaleDraft sale, Dictionary<Guid, Item> items, SiteMoment moment)
    {
        var kind = PaymentKinds.ForWholeBill([.. sale.Payments.Select(p => PaymentRules.KindOf(p.Method))]);
        var lines = sale.Lines.Select(l => new BillLineRequest(
            l.Name, new Quantity(l.Quantity), new Money(l.UnitPrice), items[l.ItemId].PriceBasis, new Money(l.Discount), l.TaxCategory));
        return new BillCalculator(new TaxRuleBook(moment.Settings.TaxRules)).Calculate(new BillRequest(
            moment.Settings.Authority, moment.BusinessDate, kind, moment.Settings.Mode, [.. lines], new Money(sale.BillDiscount)));
    }

    private static FinishedDocument CreateDocument(
        SaleDraft sale, Dictionary<Guid, Item> items, Bill bill, string number, SiteMoment moment)
    {
        var settings = moment.Settings;
        var lines = sale.Lines.Zip(bill.Lines, (line, result) => new FinishedLine(
            line.LineId, null, line.ItemId, line.VariantId, line.StockTag, line.Name, new Quantity(line.Quantity), new Money(line.UnitPrice),
            items[line.ItemId].PriceBasis, result.Discount, result.Net, result.Tax, line.TaxCategory, result.Rate)
        {
            Attributes = line.Attributes,
        });
        return new FinishedDocument([.. lines], [.. sale.Payments.Select(p => new FinishedPayment(p.Method, new Money(p.Amount), p.Reference))])
        {
            DocumentId = sale.SaleId,
            Kind = DocumentKind.Sale,
            OrderId = sale.OrderId,
            SiteId = moment.Context.SiteId,
            OperatorId = moment.Operator.UserId,
            InvoiceNumber = number,
            CompletedAt = moment.Time,
            BusinessDate = moment.BusinessDate,
            Header = new ReceiptHeader(settings.BusinessName, settings.SiteName, settings.Address, settings.TaxRegistration, moment.Operator.Name),
            IsTestMode = settings.Mode == OperatingMode.Test,
            DiscountBasis = settings.Authority.DiscountBasis,
            Language = settings.Language,
            Labels = moment.Modules.Labels.ForReceipt(settings.Language),
        };
    }

    private static async Task TakeFromStockAsync(
        FinishedDocument document, Dictionary<Guid, Item> items, EntryStamp stamp, IEngineTransaction transaction, CancellationToken cancel)
    {
        foreach (var line in document.Lines.Where(l => items[l.ItemId].IsStockTracked))
        {
            var entry = new StockEntry(
                line.ItemId, line.VariantId, line.StockTag, StockEntry.MainLocation, -line.Quantity, StockEntryKind.Sale, null, document.DocumentId, stamp);
            await transaction.Stock.AddAsync(entry, cancel).ConfigureAwait(false);
        }
    }
}
