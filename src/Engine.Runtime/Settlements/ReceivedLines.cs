using Engine.Contracts.Sales;
using Engine.Core.Settlements;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settlements;

/// <summary>Finds out which lines of a statement are new.</summary>
internal static class ReceivedLines
{
    /// <summary>
    /// A line has no number of its own in most statements. Two are the same line when everything is equal, and if a file has
    /// three equal ones, there really were three. So a file adds only what goes beyond the number that is already here.
    /// </summary>
    public static async Task<IReadOnlyList<NewSettlement>> FindNewAsync(
        PaymentMethod method, IReadOnlyList<StatementLine> lines, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (lines.Count == 0) return [];
        var known = (await transaction.Settlements.ReadReceivedAsync(method, lines.Min(l => l.Date), lines.Max(l => l.Date), cancel).ConfigureAwait(false))
            .CountBy(r => (r.Date, r.Amount, SettlementMatcher.Normalise(r.Reference))).ToDictionary();
        return
        [
            .. lines.GroupBy(l => (l.Date, l.Amount, SettlementMatcher.Normalise(l.Reference)))
                .SelectMany(same => same.Select((line, i) => new NewSettlement(line, i + 1)).Skip(known.GetValueOrDefault(same.Key))),
        ];
    }
}
