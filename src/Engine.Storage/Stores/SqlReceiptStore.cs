using Engine.Contracts.Receipts;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlReceiptStore(SqlScope scope) : IReceiptStore
{
    public async Task<int> CountAsync(Guid documentId, CancellationToken cancel) => (await scope.Session.QueryAsync(
        "SELECT COUNT(*) FROM receipt_issues WHERE document_id = @id", r => (int)r.GetInt64(0), cancel, ("id", documentId)).ConfigureAwait(false)).Single();

    public Task AddAsync(Guid documentId, int copyNumber, ReceiptMedium medium, EntryStamp stamp, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO receipt_issues (document_id, copy_number, business_id, site_id, medium, issued_at, business_date, user_id)
        VALUES (@id, @copy, @business, @site, @medium, @at, @date, @user)
        """,
        cancel, ("id", documentId), ("copy", (long)copyNumber), ("business", scope.BusinessId), ("site", scope.SiteId), ("medium", medium.ToString()),
        ("at", SqlText.From(stamp.At)), ("date", SqlText.From(stamp.BusinessDate)), ("user", stamp.UserId));

    public async Task<int> CountSlipsAsync(Guid paymentId, CancellationToken cancel) => (await scope.Session.QueryAsync(
        "SELECT COUNT(*) FROM payment_slips WHERE entry_id = @id", r => (int)r.GetInt64(0), cancel, ("id", paymentId)).ConfigureAwait(false)).Single();

    public Task AddSlipAsync(Guid paymentId, int copyNumber, ReceiptMedium medium, EntryStamp stamp, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO payment_slips (entry_id, copy_number, business_id, site_id, medium, issued_at, business_date, user_id)
        VALUES (@id, @copy, @business, @site, @medium, @at, @date, @user)
        """,
        cancel, ("id", paymentId), ("copy", (long)copyNumber), ("business", scope.BusinessId), ("site", scope.SiteId), ("medium", medium.ToString()),
        ("at", SqlText.From(stamp.At)), ("date", SqlText.From(stamp.BusinessDate)), ("user", stamp.UserId));

    public async Task<int> CountOnlineAsync(Guid documentId, CancellationToken cancel) => (await scope.Session.QueryAsync(
        "SELECT COUNT(*) FROM online_receipts WHERE document_id = @id", r => (int)r.GetInt64(0), cancel, ("id", documentId)).ConfigureAwait(false)).Single();

    public Task AddOnlineAsync(Guid documentId, EntryStamp stamp, string userName, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO online_receipts (copy_id, business_id, site_id, document_id, issued_at, business_date, user_id, user_name)
        VALUES (@copy, @business, @site, @id, @at, @date, @user, @name)
        """,
        cancel, ("copy", scope.Ids.Create()), ("business", scope.BusinessId), ("site", scope.SiteId), ("id", documentId),
        ("at", SqlText.From(stamp.At)), ("date", SqlText.From(stamp.BusinessDate)), ("user", stamp.UserId), ("name", userName));
}
