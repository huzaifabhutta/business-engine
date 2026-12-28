using Engine.Core.Closing;
using Engine.Runtime.Cash;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlCashStore(SqlScope scope) : ICashStore
{
    public Task AddAsync(CashEntry entry, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO cash_entries (entry_id, business_id, site_id, holder_id, kind, amount_paisa, reason, document_id, occurred_at, business_date, user_id)
        VALUES (@entry, @business, @site, @holder, @kind, @amount, @reason, @document, @at, @date, @user)
        """,
        cancel, [.. scope.NewEntry(entry.Stamp), ("holder", entry.HolderId), ("kind", entry.Kind.ToString()),
        ("amount", SqlAmounts.ToPaisa(entry.Amount)), ("reason", entry.Reason), ("document", entry.DocumentId)]);

    public async Task<IReadOnlyList<CashEntry>> ReadAsync(DateOnly businessDate, CancellationToken cancel) => await scope.Session.QueryAsync(
        """
        SELECT holder_id, kind, amount_paisa, reason, document_id, occurred_at, business_date, user_id FROM cash_entries
        WHERE business_id = @business AND site_id = @site AND business_date = @date ORDER BY occurred_at, entry_id
        """,
        r => new CashEntry(
            r.GetGuid(0), r.GetEnum<CashMovementKind>(1), SqlAmounts.ToMoney(r.GetInt64(2)), r.GetStringOrNull(3), r.GetGuidOrNull(4),
            new EntryStamp(SqlText.ToTime(r.GetString(5)), SqlText.ToDate(r.GetString(6)), r.GetGuid(7))),
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("date", SqlText.From(businessDate))).ConfigureAwait(false);
}
