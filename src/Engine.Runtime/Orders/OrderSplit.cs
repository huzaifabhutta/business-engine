using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Items;
using Engine.Runtime.Sales;
using Engine.Runtime.Settings;

namespace Engine.Runtime.Orders;

/// <summary>Divides the lines of an order.</summary>
/// <param name="Staying">What is left of the order.</param>
/// <param name="Leaving">The lines of the new order.</param>
internal sealed record OrderSplit(IReadOnlyList<SaleLine> Staying, IReadOnlyList<SaleLine> Leaving)
{
    public static OrderSplit Create(IReadOnlyList<SaleLine> lines, IReadOnlyList<SplitLine> parts, Dictionary<Guid, Item> items, SiteMoment moment)
    {
        if (parts.DistinctBy(p => p.LineId).Count() != parts.Count)
            throw new RefusedException("order.split-repeated", "The same line leaves the order twice.");
        var leaving = parts.ToDictionary(p => p.LineId);
        if (leaving.Keys.Except(lines.Select(l => l.LineId)).Any())
            throw new RefusedException("order.split-unknown", "The order does not have this line.");

        var split = new OrderSplit(
            [.. lines.Select(l => l with { Quantity = l.Quantity - (leaving.GetValueOrDefault(l.LineId)?.Quantity ?? 0) }).Where(l => l.Quantity > 0)],
            [.. lines.Where(l => leaving.ContainsKey(l.LineId)).Select(l => Take(l, leaving[l.LineId]))]);
        if (split.Leaving.Count == 0 || split.Staying.Count == 0)
            throw new RefusedException("order.split-empty", "Both orders need something.");
        split.CheckAmounts(lines, items, moment);
        return split;
    }

    private static SaleLine Take(SaleLine line, SplitLine part)
    {
        if (part.Quantity <= 0 || part.Quantity > line.Quantity)
            throw new RefusedException("order.split-quantity", $"Between 0 and {line.Quantity:0.###} of {line.Name} can leave the order.");
        return part.Quantity == line.Quantity ? line : line with { LineId = part.NewLineId, Quantity = part.Quantity };
    }

    /// <summary>
    /// Each line is rounded to a paisa, so two parts of a line can cost a paisa more or less than the whole line. With whole rupees
    /// and whole percents this never happens.
    /// </summary>
    private void CheckAmounts(IReadOnlyList<SaleLine> lines, Dictionary<Guid, Item> items, SiteMoment moment)
    {
        foreach (var line in lines)
        {
            // A line that moved completely has the same ID on the other side, and nothing on this one.
            var stays = Staying.SingleOrDefault(l => l.LineId == line.LineId);
            if (stays is null || stays.Quantity == line.Quantity) continue;
            var leaves = stays with { Quantity = line.Quantity - stays.Quantity };
            if (line.Discount != 0 || !AddsUp(PaymentKind.Cash) || !AddsUp(PaymentKind.Digital))
                throw new RefusedException("order.split-inexact", $"{line.Name} cannot be divided exactly. Please move all of it, or none.");

            bool AddsUp(PaymentKind kind)
            {
                var (whole, first, second) = (Bill(line), Bill(stays), Bill(leaves));
                return (first.Net + second.Net, first.Tax + second.Tax) == (whole.Net, whole.Tax);

                Core.Billing.Bill Bill(SaleLine part) => SaleBill.Calculate([part], 0, kind, items, moment);
            }
        }
    }
}
