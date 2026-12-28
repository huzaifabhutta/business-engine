using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Runtime.Items;
using Engine.Runtime.Reports;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Sales;

/// <summary>What customers did not have to pay. Operators can only give small discounts, and an owner sees all of them.</summary>
/// <param name="Full">The price of everything without any discount.</param>
/// <param name="Discount">Discounts on lines and on the bill.</param>
/// <param name="LowerPrice">What was charged below the prices of the items.</param>
internal sealed record Discounts(Money Full, Money Discount, Money LowerPrice)
{
    public static Discounts Of(SaleDraft sale, Dictionary<Guid, Item> items, Bill bill)
    {
        var full = Money.Sum(sale.Lines.Select(l => Money.Round(l.Quantity * FullPrice(l, items[l.ItemId]))));
        var asked = Money.Sum(sale.Lines.Select(l => Money.Round(l.Quantity * l.UnitPrice)));
        return new Discounts(full, bill.Discount, full - asked);
    }

    public void CheckLimit(SiteMoment moment)
    {
        if ((Discount + LowerPrice).Amount * 100 > Full.Amount * moment.Settings.OperatorDiscountPercent) moment.Require(EnginePermissions.LargeDiscount);
    }

    public async Task RecordAsync(Guid saleId, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (Discount > Money.Zero)
            await ExceptionRecorder.AddAsync(ExceptionKind.Discount, Discount, saleId, null, moment, transaction, cancel).ConfigureAwait(false);
        if (LowerPrice > Money.Zero)
            await ExceptionRecorder.AddAsync(ExceptionKind.LowerPrice, LowerPrice, saleId, null, moment, transaction, cancel).ConfigureAwait(false);
    }

    /// <summary>The price of a variant is not known here, so its module must check it.</summary>
    private static decimal FullPrice(SaleLine line, Item item) =>
        line.VariantId is null ? Math.Max(line.UnitPrice, item.Price.Amount) : line.UnitPrice;
}
