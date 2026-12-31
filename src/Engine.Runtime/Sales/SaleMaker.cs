using Engine.Contracts.Items;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Documents;
using Engine.Runtime.Items;
using Engine.Runtime.Orders;
using Engine.Runtime.Receipts;
using Engine.Runtime.Settings;
using Engine.Runtime.Stock;
using Engine.Runtime.Storage;
using Engine.Runtime.Taxes;

namespace Engine.Runtime.Sales;

/// <summary>Makes the document of a sale and puts it in the queue for the tax authority. What happens to the money is the matter of the command.</summary>
/// <param name="ids">Gives new IDs.</param>
/// <param name="recorder">Saves documents with their events.</param>
internal sealed class SaleMaker(IIdSource ids, DocumentRecorder recorder)
{
    /// <summary>Makes a new sale, and checks it like one.</summary>
    public async Task<FinishedDocument> MakeAsync(SaleDraft sale, Order? order, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        foreach (var line in sale.Lines) moment.Modules.CheckAttributes(line.Attributes);
        var items = await SoldItems.FindAsync(sale.Lines, transaction, cancel).ConfigureAwait(false);
        var bill = Calculate(sale, items, moment);
        var discounts = Discounts.Of(sale.Lines, items, bill);
        var approval = await discounts.CheckLimitAsync(sale.OrderId ?? sale.SaleId, moment, transaction, cancel).ConfigureAwait(false);
        await moment.Modules.CheckSaleAsync(sale, moment, transaction, cancel).ConfigureAwait(false);

        var known = sale with { ContactId = sale.ContactId ?? order?.Content.Fulfilment.ContactId };
        var document = await RecordAsync(known, items, bill, order is { WasInvoiced: true }, moment, transaction, cancel).ConfigureAwait(false);
        await discounts.RecordAsync(sale.SaleId, approval, moment, transaction, cancel).ConfigureAwait(false);
        await MoveStockAsync(document, StockEntryKind.Sale, moment.Stamp, transaction, cancel).ConfigureAwait(false);
        return document;
    }

    /// <summary>Makes an invoice again for another way of paying. Prices, discounts and goods stay, so nothing about them is checked or counted twice.</summary>
    public async Task<FinishedDocument> MakeAgainAsync(SaleDraft sale, Dictionary<Guid, Item> items, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        await RecordAsync(sale, items, Calculate(sale, items, moment), needsNewLines: true, moment, transaction, cancel).ConfigureAwait(false);

    /// <summary>Works out a sale for the way of paying that it names.</summary>
    public static Bill Calculate(SaleDraft sale, Dictionary<Guid, Item> items, SiteMoment moment) => SaleBill.Calculate(
        sale.Lines, sale.BillDiscount, PaymentKinds.ForWholeBill([.. sale.Payments.Select(p => PaymentRules.KindOf(p.Method))]), items, moment);

    /// <summary>Takes the goods of a sale out of the stock, or puts them back.</summary>
    public static async Task MoveStockAsync(
        FinishedDocument document, StockEntryKind kind, EntryStamp stamp, IEngineTransaction transaction, CancellationToken cancel)
    {
        foreach (var line in document.Lines)
        {
            if (await transaction.Items.FindAsync(line.ItemId, cancel).ConfigureAwait(false) is not { IsStockTracked: true }) continue;
            var entry = new StockEntry(
                line.ItemId, line.VariantId, line.StockTag, StockEntry.MainLocation, kind == StockEntryKind.Sale ? -line.Quantity : line.Quantity, kind, null,
                document.DocumentId, stamp);
            await transaction.Stock.AddAsync(entry, cancel).ConfigureAwait(false);
        }
    }

    private async Task<FinishedDocument> RecordAsync(
        SaleDraft sale, Dictionary<Guid, Item> items, Bill bill, bool needsNewLines, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (await transaction.Documents.FindAsync(sale.SaleId, cancel).ConfigureAwait(false) is { } earlier)
            throw new RefusedException("sale.exists", $"This sale was already completed as {earlier.InvoiceNumber}.");
        var number = await InvoiceNumbers.NextAsync(moment, transaction, cancel).ConfigureAwait(false);
        var document = Create(sale, items, bill, needsNewLines, number, moment);
        await recorder.RecordAsync(document, transaction, cancel).ConfigureAwait(false);
        await TaxQueue.AddSaleAsync(document, moment, transaction, cancel).ConfigureAwait(false);
        return document;
    }

    private FinishedDocument Create(SaleDraft sale, Dictionary<Guid, Item> items, Bill bill, bool needsNewLines, string number, SiteMoment moment)
    {
        var settings = moment.Settings;
        var lines = sale.Lines.Zip(bill.Lines, (line, result) => new FinishedLine(
            needsNewLines ? ids.Create() : line.LineId, null, line.ItemId, line.VariantId, line.StockTag, line.Name, new Quantity(line.Quantity),
            new Money(line.UnitPrice), items[line.ItemId].PriceBasis, result.Discount, result.Net, result.Tax, line.TaxCategory, result.Rate)
        {
            Attributes = WithSecondName(line.Attributes, items[line.ItemId]),
        });
        return new FinishedDocument([.. lines], [.. sale.Payments.Select(p => new FinishedPayment(p.Method, new Money(p.Amount), p.Reference))])
        {
            DocumentId = sale.SaleId,
            Kind = DocumentKind.Sale,
            OrderId = sale.OrderId,
            ContactId = sale.ContactId,
            SiteId = moment.Context.SiteId,
            OperatorId = moment.Operator.UserId,
            InvoiceNumber = number,
            CompletedAt = moment.Time,
            BusinessDate = moment.BusinessDate,
            Header = new ReceiptHeader(settings.BusinessName, settings.SiteName, settings.Address, settings.TaxRegistration, moment.Operator.Name),
            IsTestMode = settings.Mode == OperatingMode.Test,
            DiscountBasis = settings.Authority.DiscountBasis,
            Language = settings.Language,
            Labels = ReceiptWords.Of(moment),
        };
    }

    /// <summary>A receipt is printed again years later, so it needs the names of today.</summary>
    private static IReadOnlyDictionary<string, string>? WithSecondName(IReadOnlyDictionary<string, string>? attributes, Item item) =>
        item.SecondName is { } name ? new Dictionary<string, string>(attributes ?? new Dictionary<string, string>()) { [ItemAttributes.SecondName] = name } : attributes;
}
