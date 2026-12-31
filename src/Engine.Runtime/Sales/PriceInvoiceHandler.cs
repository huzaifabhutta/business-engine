using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Taxes;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Sales;

/// <summary>Answers <see cref="PriceInvoice"/>.</summary>
public sealed class PriceInvoiceHandler : QueryHandler<PriceInvoice, SalePrice>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override async Task<SalePrice> HandleAsync(
        PriceInvoice query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var invoice = await InvoiceDraft.FindDueAsync(query.SaleId, moment, transaction, cancel).ConfigureAwait(false);
        return new SalePrice(Total(PaymentKind.Cash), Total(PaymentKind.Digital));

        SaleTotal Total(PaymentKind kind)
        {
            // Paid as it says, the invoice stays as it is, even if a new rate has started since.
            if (InvoicePayments.KindOf(invoice.Document) == kind) return new(invoice.Document.Discount.Amount, invoice.Document.Net.Amount, invoice.Document.Tax.Amount, invoice.Document.Total.Amount);
            var bill = SaleBill.Calculate(invoice.Sale.Lines, 0, kind, invoice.Items, moment);
            return new(bill.Discount.Amount, bill.Net.Amount, bill.Tax.Amount, bill.Total.Amount);
        }
    }
}
