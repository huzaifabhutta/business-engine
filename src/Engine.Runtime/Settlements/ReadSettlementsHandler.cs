using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Core.Settlements;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settlements;

/// <summary>Answers <see cref="ReadSettlements"/>.</summary>
public sealed class ReadSettlementsHandler : QueryHandler<ReadSettlements, SettlementInfo>
{
    private const int LongestPeriod = 92;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageSettlements;

    /// <summary>Refuses a period that cannot be answered.</summary>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    internal static void CheckPeriod(DateOnly from, DateOnly to)
    {
        if (from > to) throw new RefusedException("report.dates-invalid", "The first day is after the last day.");
        if (to.DayNumber - from.DayNumber >= LongestPeriod) throw new RefusedException("settlement.period-too-long", $"Please choose at most {LongestPeriod} days.");
    }

    /// <inheritdoc/>
    protected override async Task<SettlementInfo> HandleAsync(ReadSettlements query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        SettledMethods.Require(query.Method);
        CheckPeriod(query.From, query.To);
        var view = await SettlementView.ReadAsync(query.Method, query.From, query.To, moment, transaction, cancel).ConfigureAwait(false);
        var payments = view.Result.Payments.Where(p => IsAskedFor(p.Payment.Date)).ToList();
        var money = view.Result.Received.Where(m => IsAskedFor(m.Money.Date)).ToList();

        var outcomes = view.Result.Payments.ToDictionary(p => p.Payment.Key);
        var received = view.Result.Received.ToDictionary(m => m.Money.SettlementId, m => m.Money.Amount.Amount);
        var decisions = view.Decisions.GroupBy(d => d.Decision.SettlementId).ToDictionary(d => d.Key, d => d.Last());
        return new SettlementInfo(
            [.. view.Terms.Select(t => new TermsInfo(t.StartsOn, t.FeePercent, t.FixedFee.Amount, t.NormalDays))],
            [.. payments.GroupBy(p => p.Status).OrderBy(g => g.Key).Select(g => new SettlementTotal(g.Key, g.Count(), g.Sum(p => p.Payment.Amount.Amount)))],
            [.. money.GroupBy(m => m.Status).OrderBy(g => g.Key).Select(g => new SettlementTotal(g.Key, g.Count(), g.Sum(m => m.Money.Amount.Amount)))],
            payments.Where(p => p.SettlementId is not null).Sum(p => p.Payment.Amount.Amount - received[p.SettlementId!.Value]),
            [.. payments.Where(p => query.WithMatched || p.Status != SettlementStatus.Matched).Select(p => Describe(p.Payment.Key))],
            [.. money.Where(m => query.WithMatched || m.Status != SettlementStatus.Matched).Select(DescribeMoney)]);

        bool IsAskedFor(DateOnly date) => date >= query.From && date <= query.To;

        PaymentInfo Describe(PaymentKey key)
        {
            var (payment, site, number) = view.Payments[key];
            return new PaymentInfo(key.DocumentId, key.Position, site, number, payment.Date, payment.Amount.Amount, payment.Reference, outcomes[key].Status);
        }

        MoneyInfo DescribeMoney(MoneyOutcome outcome)
        {
            var (id, amount, date, reference) = outcome.Money;
            var last = decisions.GetValueOrDefault(id);
            return new MoneyInfo(
                id, date, amount.Amount, reference, outcome.Status, outcome.Reason, outcome.Payment is { } key ? Describe(key) : null,
                [.. outcome.Candidates.Select(Describe)],
                last is null ? null : new DecisionInfo(last.Decision.Action, last.Person, last.At, last.Reason));
        }
    }
}
