using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Documents;
using Engine.Runtime.Orders;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Sales;

/// <summary>Carries out <see cref="IssueInvoice"/>.</summary>
/// <param name="ids">Gives new IDs.</param>
/// <param name="recorder">Saves documents with their events.</param>
public sealed class IssueInvoiceHandler(IIdSource ids, DocumentRecorder recorder) : CommandHandler<IssueInvoice, CompletedSale>
{
    private readonly SaleMaker _maker = new(ids, recorder);

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    public override string OtherPermission => EnginePermissions.Collect;

    /// <inheritdoc/>
    protected override async Task<CompletedSale> HandleAsync(
        IssueInvoice command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var sale = command.Sale;
        if (sale.OrderId is not { } orderId) throw new RefusedException("invoice.order-missing", "Only an order can have an invoice before it is paid.");
        moment = await Collecting.PrepareAsync(orderId, moment, transaction, cancel).ConfigureAwait(false);
        if (await transaction.Documents.FindAsync(sale.SaleId, cancel).ConfigureAwait(false) is { } earlier)
            throw new RefusedException("sale.exists", $"This sale was already completed as {earlier.InvoiceNumber}.");
        var order = await OrderPayment.CheckAsync(sale, orderId, transaction, cancel).ConfigureAwait(false);
        var expected = OrderPayment.NewPayments(sale.Payments, order);
        if (expected.Count == 0) throw new RefusedException("invoice.nothing-due", "Nothing is left to pay. Complete the sale instead.");
        if (expected.Any(p => p.Method == PaymentMethod.CustomerCredit))
            throw new RefusedException("invoice.on-credit", "What a customer pays later is no open invoice. Complete the sale instead.");

        var document = await _maker.MakeAsync(sale, order, moment, transaction, cancel).ConfigureAwait(false);
        var due = Money.Sum(expected.Select(p => new Money(p.Amount)));
        await transaction.Invoices.SaveAsync(document.DocumentId, InvoiceState.Due, due, moment.Time, cancel).ConfigureAwait(false);
        await transaction.Invoices.AddPaymentsAsync(document.DocumentId, order.Content.Advances, moment.Stamp, cancel).ConfigureAwait(false);

        var invoice = new OrderInvoice(document.DocumentId, document.InvoiceNumber, document.Total.Amount, due.Amount, sale.Payments, moment.Time);
        await OrderRecorder.SaveAsync(
            order with { Invoice = invoice, WasInvoiced = true, Version = order.Version + 1 }, "order.invoiced", moment, transaction, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(
            moment.Context, "invoice.issued", document.DocumentId, new { document.InvoiceNumber, document.Total, due }, cancel).ConfigureAwait(false);
        return document.ToResult();
    }
}
