using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Runtime.Items;
using Engine.Runtime.Settings;

namespace Engine.Runtime.Sales;

/// <summary>Lets operators give small discounts only.</summary>
internal static class DiscountLimit
{
    public static void Check(SaleDraft sale, Dictionary<Guid, Item> items, Bill bill, SiteMoment moment)
    {
        if (moment.Allows(EnginePermissions.LargeDiscount)) return;

        var full = Money.Sum(sale.Lines.Select(l => Money.Round(l.Quantity * FullPrice(l, items[l.ItemId]))));
        var asked = Money.Sum(sale.Lines.Select(l => Money.Round(l.Quantity * l.UnitPrice)));
        var given = full - asked + bill.Discount;
        if (given.Amount * 100 > full.Amount * moment.Settings.OperatorDiscountPercent) moment.Require(EnginePermissions.LargeDiscount);
    }

    /// <summary>A lower price than usual is a discount too. The price of a variant is not known here, so its module must check it.</summary>
    private static decimal FullPrice(SaleLine line, Item item) =>
        line.VariantId is null ? Math.Max(line.UnitPrice, item.Price.Amount) : line.UnitPrice;
}
