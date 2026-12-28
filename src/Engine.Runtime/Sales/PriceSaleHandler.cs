using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Taxes;
using Engine.Runtime.Orders;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Sales;

/// <summary>Answers <see cref="PriceSale"/>.</summary>
public sealed class PriceSaleHandler : QueryHandler<PriceSale, SalePrice>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<SalePrice> HandleAsync(
        PriceSale query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var items = await SoldItems.FindAsync(query.Lines, transaction, cancel).ConfigureAwait(false);
        return new SalePrice(Total(PaymentKind.Cash), Total(PaymentKind.Digital));

        SaleTotal Total(PaymentKind kind)
        {
            var bill = SaleBill.Calculate(query.Lines, query.BillDiscount, kind, items, moment);
            return new SaleTotal(bill.Discount.Amount, bill.Net.Amount, bill.Tax.Amount, bill.Total.Amount);
        }
    }
}
