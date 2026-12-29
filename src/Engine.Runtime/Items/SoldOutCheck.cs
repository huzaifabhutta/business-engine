using Engine.Contracts.Sales;
using Engine.Core.Refusals;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Items;

/// <summary>Refuses to order more of something that is sold out.</summary>
internal static class SoldOutCheck
{
    /// <param name="lines">What is ordered.</param>
    /// <param name="before">What was ordered before, and may stay.</param>
    /// <param name="now">The time.</param>
    /// <param name="transaction">Knows what is sold out.</param>
    /// <param name="cancel">Stops reading.</param>
    public static async Task CheckAsync(
        IEnumerable<SaleLine> lines, IEnumerable<SaleLine> before, DateTimeOffset now, IEngineTransaction transaction, CancellationToken cancel)
    {
        var soldOut = await transaction.Items.ReadSoldOutAsync(now, cancel).ConfigureAwait(false);
        if (soldOut.Count == 0) return;

        var known = before.GroupBy(l => (l.ItemId, l.VariantId)).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
        foreach (var wanted in lines.GroupBy(l => (l.ItemId, l.VariantId)))
        {
            if (wanted.Sum(l => l.Quantity) > known.GetValueOrDefault(wanted.Key)
                && soldOut.Any(s => s.ItemId == wanted.Key.ItemId && (s.VariantId is null || s.VariantId == wanted.Key.VariantId)))
            {
                throw new RefusedException("order.sold-out", $"{wanted.First().Name} is sold out.");
            }
        }
    }
}
