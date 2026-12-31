using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Billing;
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
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override async Task<SalePrice> HandleAsync(
        PriceSale query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var items = await SoldItems.FindAsync(query.Lines, transaction, cancel).ConfigureAwait(false);
        var (cash, digital) = (Calculate(PaymentKind.Cash), Calculate(PaymentKind.Digital));
        var discounts = Discounts.Of(query.Lines, items, cash);
        var isAllowed = !discounts.IsTooMuchFor(moment)
            || (query.SubjectId is { } subject && await discounts.FindApprovalAsync(subject, moment, transaction, cancel).ConfigureAwait(false) is not null);
        return new SalePrice(TotalOf(cash), TotalOf(digital)) { ApprovalNeeded = isAllowed ? null : (discounts.Discount + discounts.LowerPrice).Amount };

        Bill Calculate(PaymentKind kind) => SaleBill.Calculate(query.Lines, query.BillDiscount, kind, items, moment);

        static SaleTotal TotalOf(Bill bill) => new(bill.Discount.Amount, bill.Net.Amount, bill.Tax.Amount, bill.Total.Amount);
    }
}
