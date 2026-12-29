using Engine.Contracts.Sales;
using Engine.Core.Settlements;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settlements;

/// <summary>The payments of one method in a period and around it, compared with the money received.</summary>
/// <param name="Result">What became of each.</param>
/// <param name="Payments">Where to find the sale of each payment.</param>
/// <param name="Decisions">All decisions of the business, the oldest first.</param>
/// <param name="Terms">The terms of the method, the newest first.</param>
internal sealed record SettlementView(
    SettlementResult Result, IReadOnlyDictionary<PaymentKey, SettledPayment> Payments, IReadOnlyList<RecordedDecision> Decisions,
    IReadOnlyList<SettlementTerms> Terms)
{
    /// <summary>Finds the payments of a period whose money should have come.</summary>
    /// <param name="firstDay">The first day.</param>
    /// <param name="lastDay">The last day.</param>
    /// <returns>The payments, the oldest first.</returns>
    public IEnumerable<SettledPayment> FindMissing(DateOnly firstDay, DateOnly lastDay) => Result.Payments
        .Where(p => p.Status == SettlementStatus.Missing && p.Payment.Date >= firstDay && p.Payment.Date <= lastDay).Select(p => Payments[p.Payment.Key]);

    public static async Task<SettlementView> ReadAsync(
        PaymentMethod method, DateOnly firstDay, DateOnly lastDay, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var store = transaction.Settlements;
        var (from, to) = (firstDay.AddDays(-SettlementMatcher.Neighbourhood), lastDay.AddDays(SettlementMatcher.Neighbourhood));
        var sites = (await transaction.Settings.ReadAllSitesAsync(cancel).ConfigureAwait(false)).Select(s => s.SiteId).ToArray();
        var payments = await store.ReadPaymentsAsync(method, sites, from, to, cancel).ConfigureAwait(false);
        var received = await store.ReadReceivedAsync(method, from, to, cancel).ConfigureAwait(false);
        var terms = await store.ReadTermsAsync(method, cancel).ConfigureAwait(false);
        var decisions = await store.ReadDecisionsAsync(cancel).ConfigureAwait(false);
        var result = SettlementMatcher.Match([.. payments.Select(p => p.Payment)], received, terms, [.. decisions.Select(d => d.Decision)], moment.BusinessDate);
        return new SettlementView(result, payments.ToDictionary(p => p.Payment.Key), decisions, terms);
    }
}
