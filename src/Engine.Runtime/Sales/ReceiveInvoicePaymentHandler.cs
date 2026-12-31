using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Documents;
using Engine.Runtime.Orders;
using Engine.Runtime.Returns;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Sales;

/// <summary>Carries out <see cref="ReceiveInvoicePayment"/>.</summary>
/// <param name="ids">Gives new IDs.</param>
/// <param name="recorder">Saves documents with their events.</param>
public sealed class ReceiveInvoicePaymentHandler(IIdSource ids, DocumentRecorder recorder) : CommandHandler<ReceiveInvoicePayment, CompletedSale>
{
    private readonly SaleMaker _maker = new(ids, recorder);
    private readonly InvoiceCanceller _canceller = new(ids, recorder);

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    public override string OtherPermission => EnginePermissions.Collect;

    /// <inheritdoc/>
    protected override async Task<CompletedSale> HandleAsync(
        ReceiveInvoicePayment command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        moment = await Collecting.PrepareAsync(command.SaleId, moment, transaction, cancel).ConfigureAwait(false);
        var invoice = await InvoiceDraft.FindDueAsync(command.SaleId, moment, transaction, cancel).ConfigureAwait(false);
        var order = await invoice.FindOrderAsync(transaction, cancel).ConfigureAwait(false);
        var payments = OrderPayment.NewPayments(command.Payments, order);
        if (payments.Any(p => p.Amount <= 0)) throw new RefusedException("document.payment-invalid", "A payment must be more than zero.");
        PaymentPoster.CheckCredit(payments, moment);

        var paid = NeedsAnother(invoice, command.Payments, moment)
            ? await ReplaceAsync(invoice, command, moment, transaction, cancel).ConfigureAwait(false)
            : await KeepAsync(invoice.Document, command.Payments, payments, moment, transaction, cancel).ConfigureAwait(false);
        await PaymentPoster.PostAsync(
            paid.DocumentId, DocumentKind.Sale, payments, order.CashHolderId ?? moment.Drawer, command.ContactId, moment.Stamp, transaction, cancel).ConfigureAwait(false);
        await OrderPayment.FinishAsync(order, paid.DocumentId, moment, transaction, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(
            moment.Context, "invoice.paid", paid.DocumentId,
            new { paid.InvoiceNumber, paid.Total, replaced = paid == invoice.Document ? null : invoice.Document.InvoiceNumber }, cancel).ConfigureAwait(false);
        return paid.ToResult();
    }

    /// <summary>Another way of paying alone changes nothing. Only another rate makes the invoice wrong.</summary>
    private static bool NeedsAnother(InvoiceDraft invoice, IReadOnlyList<Payment> payments, SiteMoment moment)
    {
        if (InvoicePayments.KindOf(payments.Select(p => p.Method)) == InvoicePayments.KindOf(invoice.Document)) return false;
        var bill = SaleMaker.Calculate(invoice.Sale with { Payments = payments }, invoice.Items, moment);
        return bill.Tax != invoice.Document.Tax || bill.Total != invoice.Document.Total;
    }

    private static async Task<FinishedDocument> KeepAsync(
        FinishedDocument invoice, IReadOnlyList<Payment> all, List<Payment> received, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var paid = Money.Sum(all.Select(p => new Money(p.Amount)));
        if (paid != invoice.Total) throw new RefusedException("document.not-paid", $"The total is {invoice.Total}, but the payments are {paid}.");
        await transaction.Invoices.SaveAsync(invoice.DocumentId, InvoiceState.Paid, Money.Zero, moment.Time, cancel).ConfigureAwait(false);
        await transaction.Invoices.AddPaymentsAsync(invoice.DocumentId, received, moment.Stamp, cancel).ConfigureAwait(false);
        return invoice;
    }

    private async Task<FinishedDocument> ReplaceAsync(
        InvoiceDraft invoice, ReceiveInvoicePayment command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        await _canceller.CancelAsync(invoice.Document, null, moment, transaction, cancel).ConfigureAwait(false);
        var sale = invoice.Sale with { SaleId = command.ReplacementId, Payments = command.Payments, ContactId = command.ContactId ?? invoice.Sale.ContactId };
        return await _maker.MakeAgainAsync(sale, invoice.Items, moment, transaction, cancel).ConfigureAwait(false);
    }
}
