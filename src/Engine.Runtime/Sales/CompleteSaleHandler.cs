using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Documents;
using Engine.Runtime.Licences;
using Engine.Runtime.Orders;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Sales;

/// <summary>Carries out <see cref="CompleteSale"/>: the document, payments, cash and stock are saved together.</summary>
/// <param name="ids">Gives new IDs.</param>
/// <param name="recorder">Saves documents with their events.</param>
/// <param name="licences">Checks whether something new may begin, or null if this program asks for no licence.</param>
public sealed class CompleteSaleHandler(IIdSource ids, DocumentRecorder recorder, LicenceGuard? licences) : CommandHandler<CompleteSale, CompletedSale>
{
    private readonly SaleMaker _maker = new(ids, recorder);

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    public override string OtherPermission => EnginePermissions.Collect;

    /// <inheritdoc/>
    protected override async Task<CompletedSale> HandleAsync(
        CompleteSale command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var sale = command.Sale;
        moment = await Collecting.PrepareAsync(sale.OrderId, moment, transaction, cancel).ConfigureAwait(false);
        if (await transaction.Documents.FindAsync(sale.SaleId, cancel).ConfigureAwait(false) is { } earlier)
            throw new RefusedException("sale.exists", $"This sale was already completed as {earlier.InvoiceNumber}.");
        if (sale.OrderId is null && licences is not null) await licences.RequireAsync(moment, transaction, cancel).ConfigureAwait(false);
        var order = sale.OrderId is { } orderId ? await OrderPayment.CheckAsync(sale, orderId, transaction, cancel).ConfigureAwait(false) : null;
        var document = await _maker.MakeAsync(sale, order, moment, transaction, cancel).ConfigureAwait(false);

        var payments = order is null ? sale.Payments : OrderPayment.NewPayments(sale.Payments, order);
        PaymentPoster.CheckCredit(payments, moment);
        await PaymentPoster.PostAsync(
            document.DocumentId, DocumentKind.Sale, payments, order?.CashHolderId ?? moment.Drawer, sale.ContactId, moment.Stamp, transaction, cancel)
            .ConfigureAwait(false);
        if (order is not null) await OrderPayment.FinishAsync(order, sale.SaleId, moment, transaction, cancel).ConfigureAwait(false);

        await transaction.Audit.AddAsync(
            moment.Context, "sale.completed", document.DocumentId,
            new { document.InvoiceNumber, document.Discount, document.Net, document.Tax, document.Total }, cancel).ConfigureAwait(false);
        return document.ToResult();
    }
}
