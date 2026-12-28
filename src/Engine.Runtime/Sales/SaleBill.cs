using Engine.Contracts.Sales;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Core.Taxes;
using Engine.Runtime.Items;
using Engine.Runtime.Settings;

namespace Engine.Runtime.Sales;

/// <summary>Calculates the bill of a sale. Everything that shows or charges a price uses it, so they cannot differ.</summary>
internal static class SaleBill
{
    public static Bill Calculate(
        IEnumerable<SaleLine> lines, decimal billDiscount, PaymentKind kind, Dictionary<Guid, Item> items, SiteMoment moment)
    {
        var requests = lines.Select(l => new BillLineRequest(
            l.Name, new Quantity(l.Quantity), new Money(l.UnitPrice), items[l.ItemId].PriceBasis, new Money(l.Discount), l.TaxCategory));
        return new BillCalculator(new TaxRuleBook(moment.Settings.TaxRules)).Calculate(new BillRequest(
            moment.Settings.Authority, moment.BusinessDate, kind, moment.Settings.Mode, [.. requests], new Money(billDiscount)));
    }
}
