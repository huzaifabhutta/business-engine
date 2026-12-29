using Engine.Contracts.Sales;
using Engine.Core.Settlements;
using Engine.Runtime.Settlements;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

/// <summary>Only used in the cloud, so it may use what only PostgreSQL has.</summary>
internal sealed class SqlSettlementStore(SqlScope scope) : ISettlementStore
{
    private const decimal TenThousandths = 10_000m;

    public Task LockAsync(CancellationToken cancel) => scope.Session.QueryAsync(
        "SELECT pg_advisory_xact_lock(hashtextextended(@business, 2))", _ => 0, cancel, ("business", scope.BusinessId.ToString()));

    public async Task<IReadOnlyList<ReceivedMoney>> ReadReceivedAsync(PaymentMethod method, DateOnly firstDay, DateOnly lastDay, CancellationToken cancel) =>
        await scope.Session.QueryAsync(
            """
            SELECT settlement_id, amount_paisa, received_on, reference FROM settlements
            WHERE business_id = @business AND method = @method AND received_on BETWEEN @from AND @to
            ORDER BY received_on, amount_paisa, reference_key, occurrence
            """,
            r => new ReceivedMoney(r.GetGuid(0), SqlAmounts.ToMoney(r.GetInt64(1)), SqlText.ToDate(r.GetString(2)), r.GetStringOrNull(3)),
            cancel, ("business", scope.BusinessId), ("method", method.ToString()), ("from", SqlText.From(firstDay)), ("to", SqlText.From(lastDay))).ConfigureAwait(false);

    public Task AddAsync(PaymentMethod method, IReadOnlyList<NewSettlement> settlements, EntryStamp stamp, string userName, CancellationToken cancel) =>
        scope.Session.ExecuteAsync(
            """
            INSERT INTO settlements (settlement_id, business_id, site_id, method, received_on, amount_paisa, reference, reference_key, occurrence, added_at, user_id, user_name)
            SELECT n.id, @business, @site, @method, n.day, n.amount, NULLIF(n.reference, ''), n.key, n.occurrence, @at, @user, @name
            FROM unnest(@ids, @days, @amounts, @references, @keys, @occurrences) AS n (id, day, amount, reference, key, occurrence)
            """,
            cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("method", method.ToString()), ("at", SqlText.From(stamp.At)),
            ("user", stamp.UserId), ("name", userName),
            ("ids", settlements.Select(_ => scope.Ids.Create()).ToArray()),
            ("days", settlements.Select(s => SqlText.From(s.Line.Date)).ToArray()),
            ("amounts", settlements.Select(s => SqlAmounts.ToPaisa(s.Line.Amount)).ToArray()),
            ("references", settlements.Select(s => s.Line.Reference ?? string.Empty).ToArray()),
            ("keys", settlements.Select(s => SettlementMatcher.Normalise(s.Line.Reference) ?? string.Empty).ToArray()),
            ("occurrences", settlements.Select(s => (long)s.Occurrence).ToArray()));

    public async Task<IReadOnlyList<SettlementTerms>> ReadTermsAsync(PaymentMethod method, CancellationToken cancel) => await scope.Session.QueryAsync(
        """
        SELECT starts_on, fee_percent_ten_thousandths, fixed_fee_paisa, normal_days FROM settlement_terms
        WHERE business_id = @business AND method = @method ORDER BY starts_on DESC
        """,
        r => new SettlementTerms(SqlText.ToDate(r.GetString(0)), r.GetInt64(1) / TenThousandths, SqlAmounts.ToMoney(r.GetInt64(2)), (int)r.GetInt64(3)),
        cancel, ("business", scope.BusinessId), ("method", method.ToString())).ConfigureAwait(false);

    public Task SaveTermsAsync(PaymentMethod method, SettlementTerms terms, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO settlement_terms (business_id, method, starts_on, fee_percent_ten_thousandths, fixed_fee_paisa, normal_days)
        VALUES (@business, @method, @starts, @percent, @fee, @days)
        ON CONFLICT (business_id, method, starts_on) DO UPDATE SET
          fee_percent_ten_thousandths = excluded.fee_percent_ten_thousandths, fixed_fee_paisa = excluded.fixed_fee_paisa, normal_days = excluded.normal_days
        """,
        cancel, ("business", scope.BusinessId), ("method", method.ToString()), ("starts", SqlText.From(terms.StartsOn)),
        ("percent", (long)(terms.FeePercent * TenThousandths)), ("fee", SqlAmounts.ToPaisa(terms.FixedFee)), ("days", (long)terms.NormalDays));
}
