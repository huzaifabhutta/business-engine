using Engine.Core.Closing;
using Engine.Runtime.Cash;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlCashStore(SqlScope scope) : ICashStore
{
    public Task AddAsync(CashEntry entry, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO cash_entries (entry_id, business_id, site_id, holder_id, kind, amount_paisa, reason, document_id, order_id,
          occurred_at, business_date, user_id)
        VALUES (@entry, @business, @site, @holder, @kind, @amount, @reason, @document, @order, @at, @date, @user)
        """,
        cancel, [.. scope.NewEntry(entry.Stamp), ("holder", entry.HolderId), ("kind", entry.Kind.ToString()),
        ("amount", SqlAmounts.ToPaisa(entry.Amount)), ("reason", entry.Reason), ("document", entry.DocumentId), ("order", entry.OrderId)]);

    public Task<IReadOnlyList<CashEntry>> ReadAsync(DateOnly businessDate, CancellationToken cancel) => ReadWhereAsync("business_date = @date", businessDate, cancel);

    public Task<IReadOnlyList<CashEntry>> ReadSinceAsync(DateOnly first, CancellationToken cancel) => ReadWhereAsync("business_date >= @date", first, cancel);

    public Task SaveOfferAsync(Guid userId, DateTimeOffset at, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO cash_offers (business_id, site_id, user_id, offered_at) VALUES (@business, @site, @user, @at)
        ON CONFLICT (business_id, site_id, user_id) DO UPDATE SET offered_at = excluded.offered_at
        """,
        cancel, [.. Of(userId), ("at", SqlText.From(at))]);

    public Task RemoveOfferAsync(Guid userId, CancellationToken cancel) =>
        scope.Session.ExecuteAsync("DELETE FROM cash_offers WHERE business_id = @business AND site_id = @site AND user_id = @user", cancel, Of(userId));

    public async Task<DateTimeOffset?> FindOfferAsync(Guid userId, CancellationToken cancel) => (await scope.Session.QueryAsync(
        "SELECT offered_at FROM cash_offers WHERE business_id = @business AND site_id = @site AND user_id = @user",
        r => (DateTimeOffset?)SqlText.ToTime(r.GetString(0)), cancel, Of(userId)).ConfigureAwait(false)).SingleOrDefault();

    private (string Name, object? Value)[] Of(Guid userId) => [("business", scope.BusinessId), ("site", scope.SiteId), ("user", userId)];

    private async Task<IReadOnlyList<CashEntry>> ReadWhereAsync(string days, DateOnly date, CancellationToken cancel) => await scope.Session.QueryAsync(
        $"""
        SELECT holder_id, kind, amount_paisa, reason, document_id, order_id, occurred_at, business_date, user_id FROM cash_entries
        WHERE business_id = @business AND site_id = @site AND {days} ORDER BY occurred_at, entry_id
        """,
        r => new CashEntry(
            r.GetGuid(0), r.GetEnum<CashMovementKind>(1), SqlAmounts.ToMoney(r.GetInt64(2)), r.GetStringOrNull(3), r.GetGuidOrNull(4),
            r.GetGuidOrNull(5), new EntryStamp(SqlText.ToTime(r.GetString(6)), SqlText.ToDate(r.GetString(7)), r.GetGuid(8))),
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("date", SqlText.From(date))).ConfigureAwait(false);
}
