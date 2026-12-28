using Engine.Contracts.Commands;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Contracts.Tax;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Commands;
using Engine.Runtime.Documents;
using Engine.Runtime.Items;
using Engine.Runtime.Labels;
using Engine.Runtime.Settings;
using Engine.Runtime.Stock;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Sales;

/// <summary>Carries out <see cref="CompleteSale"/>: the document, payments, cash and stock are saved together.</summary>
/// <param name="time">The clock.</param>
/// <param name="recorder">Saves documents with their events.</param>
/// <param name="labels">The words on receipts.</param>
public sealed class CompleteSaleHandler(TimeProvider time, DocumentRecorder recorder, LabelBook labels) : CommandHandler<CompleteSale, CompletedSale>
{
    /// <inheritdoc/>
    protected override async Task<CompletedSale> HandleAsync(
        CompleteSale command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var sale = command.Sale;
        var moment = await SiteMoment.ReadAsync(time, context, transaction, cancel).ConfigureAwait(false);
        await RefuseRepeatsAsync(sale, transaction, cancel).ConfigureAwait(false);

        var items = await FindItemsAsync(sale.Lines, transaction, cancel).ConfigureAwait(false);
        var bill = Calculate(sale, items, moment);
        var number = await InvoiceNumbers.NextAsync(moment, transaction, cancel).ConfigureAwait(false);
        var document = CreateDocument(sale, items, bill, number, moment, context);

        await recorder.RecordAsync(document, transaction, cancel).ConfigureAwait(false);
        await transaction.Documents.SetTaxResultAsync(
            document.DocumentId, new TaxResult(TaxStatus.NotRequired, null, null, null), cancel).ConfigureAwait(false);

        await PaymentPoster.PostAsync(
            document.DocumentId, DocumentKind.Sale, document.Payments, context.DeviceId, sale.ContactId, moment.Stamp, transaction, cancel).ConfigureAwait(false);
        await TakeFromStockAsync(document, items, moment.Stamp, transaction, cancel).ConfigureAwait(false);

        await transaction.Audit.AddAsync(
            context, "sale.completed", document.DocumentId,
            new { document.InvoiceNumber, document.Discount, document.Net, document.Tax, document.Total }, cancel).ConfigureAwait(false);
        return new CompletedSale(document.DocumentId, number, document.Net.Amount, document.Tax.Amount, document.Total.Amount);
    }

    private static async Task RefuseRepeatsAsync(SaleDraft sale, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (await transaction.Documents.FindAsync(sale.SaleId, cancel).ConfigureAwait(false) is { } earlier)
            throw new RefusedException("sale.exists", $"This sale was already completed as {earlier.InvoiceNumber}.");
        if (sale.Lines.DistinctBy(l => l.LineId).Count() != sale.Lines.Count)
            throw new RefusedException("sale.line-repeated", "Two lines of the sale have the same ID.");
    }

    private static async Task<Dictionary<Guid, Item>> FindItemsAsync(
        IReadOnlyList<SaleLine> lines, IEngineTransaction transaction, CancellationToken cancel)
    {
        var items = new Dictionary<Guid, Item>();
        foreach (var line in lines)
        {
            if (!items.TryGetValue(line.ItemId, out var item))
            {
                item = await transaction.Items.FindAsync(line.ItemId, cancel).ConfigureAwait(false)
                    ?? throw new RefusedException("sale.item-unknown", $"{line.Name} is not in the list of items.");
                items.Add(line.ItemId, item);
            }

            // Otherwise a wrong or changed screen could sell something without its tax.
            if (line.TaxCategory != item.TaxCategory)
                throw new RefusedException("sale.tax-category-wrong", $"{line.Name} belongs to the tax category '{item.TaxCategory}'.");
        }

        return items;
    }

    private static Bill Calculate(SaleDraft sale, Dictionary<Guid, Item> items, SiteMoment moment)
    {
        var kind = PaymentKinds.ForWholeBill([.. sale.Payments.Select(p => PaymentRules.KindOf(p.Method))]);
        var lines = sale.Lines.Select(l => new BillLineRequest(
            l.Name, new Quantity(l.Quantity), new Money(l.UnitPrice), items[l.ItemId].PriceBasis, new Money(l.Discount), l.TaxCategory));
        return new BillCalculator(new TaxRuleBook(moment.Settings.TaxRules)).Calculate(new BillRequest(
            moment.Settings.Authority, moment.BusinessDate, kind, moment.Settings.Mode, [.. lines], new Money(sale.BillDiscount)));
    }

    private FinishedDocument CreateDocument(
        SaleDraft sale, Dictionary<Guid, Item> items, Bill bill, string number, SiteMoment moment, CommandContext context)
    {
        var settings = moment.Settings;
        var lines = sale.Lines.Zip(bill.Lines, (line, result) => new FinishedLine(
            line.LineId, null, line.ItemId, line.VariantId, line.StockTag, line.Name, new Quantity(line.Quantity), new Money(line.UnitPrice),
            items[line.ItemId].PriceBasis, result.Discount, result.Net, result.Tax, line.TaxCategory, result.Rate));
        return new FinishedDocument([.. lines], [.. sale.Payments.Select(p => new FinishedPayment(p.Method, new Money(p.Amount), p.Reference))])
        {
            DocumentId = sale.SaleId,
            Kind = DocumentKind.Sale,
            OrderId = sale.OrderId,
            SiteId = context.SiteId,
            OperatorId = context.UserId,
            InvoiceNumber = number,
            CompletedAt = moment.Time,
            BusinessDate = moment.BusinessDate,
            Header = new ReceiptHeader(settings.BusinessName, settings.SiteName, settings.Address, settings.TaxRegistration, moment.Operator.Name),
            IsTestMode = settings.Mode == OperatingMode.Test,
            DiscountBasis = settings.Authority.DiscountBasis,
            Language = settings.Language,
            Labels = labels.ForReceipt(settings.Language),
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
