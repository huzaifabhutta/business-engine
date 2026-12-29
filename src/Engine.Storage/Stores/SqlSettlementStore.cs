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

    public async Task<bool> HasReceivedAsync(PaymentMethod method, CancellationToken cancel) => (await scope.Session.QueryAsync(
        "SELECT 1 FROM settlements WHERE business_id = @business AND method = @method LIMIT 1",
        _ => true, cancel, ("business", scope.BusinessId), ("method", method.ToString())).ConfigureAwait(false)).Count > 0;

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

    public async Task<(PaymentMethod Method, DateOnly Date)?> FindReceivedAsync(Guid settlementId, CancellationToken cancel) =>
        (await scope.Session.QueryAsync<(PaymentMethod, DateOnly)?>(
            "SELECT method, received_on FROM settlements WHERE business_id = @business AND settlement_id = @id",
            r => (r.GetEnum<PaymentMethod>(0), SqlText.ToDate(r.GetString(1))), cancel, ("business", scope.BusinessId), ("id", settlementId)).ConfigureAwait(false)).SingleOrDefault();

    public async Task<IReadOnlyList<SettledPayment>> ReadPaymentsAsync(
        PaymentMethod method, IReadOnlyList<Guid> siteIds, DateOnly firstDay, DateOnly lastDay, CancellationToken cancel) => await scope.Session.QueryAsync(
        """
        SELECT p.document_id, p.position, p.amount_paisa, p.reference, d.kind, d.business_date, d.site_id, d.invoice_number
        FROM documents d JOIN document_payments p ON p.document_id = d.document_id
        WHERE d.business_id = @business AND d.site_id = ANY(@sites) AND d.business_date BETWEEN @from AND @to AND p.method = @method
        ORDER BY d.business_date, d.completed_at, d.invoice_number, p.position
        """,
        r =>
        {
            // What goes back to the customer counts as negative, as in every report.
            var amount = SqlAmounts.ToMoney(r.GetInt64(2));
            var payment = new ExpectedPayment(
                new PaymentKey(r.GetGuid(0), (int)r.GetInt64(1)), r.GetEnum<DocumentKind>(4) == DocumentKind.CreditNote ? -amount : amount,
                SqlText.ToDate(r.GetString(5)), r.GetStringOrNull(3));
            return new SettledPayment(payment, r.GetGuid(6), r.GetString(7));
        },
        cancel, ("business", scope.BusinessId), ("sites", siteIds.ToArray()), ("from", SqlText.From(firstDay)), ("to", SqlText.From(lastDay)),
        ("method", method.ToString())).ConfigureAwait(false);

    public async Task<IReadOnlyList<RecordedDecision>> ReadDecisionsAsync(CancellationToken cancel) => await scope.Session.QueryAsync(
        """
        SELECT action, settlement_id, document_id, payment_position, reason, user_name, decided_at FROM settlement_decisions
        WHERE business_id = @business ORDER BY position
        """,
        r => new RecordedDecision(
            new MatchDecision(r.GetEnum<MatchAction>(0), r.GetGuid(1), r.GetGuidOrNull(2) is { } document ? new PaymentKey(document, (int)r.GetInt64(3)) : null),
            r.GetStringOrNull(4), r.GetString(5), SqlText.ToTime(r.GetString(6))),
        cancel, ("business", scope.BusinessId)).ConfigureAwait(false);

    public Task AddDecisionAsync(int position, RecordedDecision decision, Guid userId, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO settlement_decisions
          (business_id, position, site_id, action, settlement_id, document_id, payment_position, reason, decided_at, user_id, user_name)
        VALUES (@business, @position, @site, @action, @settlement, @document, @payment, @reason, @at, @user, @name)
        """,
        cancel, ("business", scope.BusinessId), ("position", (long)position), ("site", scope.SiteId), ("action", decision.Decision.Action.ToString()),
        ("settlement", decision.Decision.SettlementId), ("document", decision.Decision.Payment?.DocumentId), ("payment", (long?)decision.Decision.Payment?.Position),
        ("reason", decision.Reason), ("at", SqlText.From(decision.At)), ("user", userId), ("name", decision.Person));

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
