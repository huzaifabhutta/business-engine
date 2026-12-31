using Engine.Contracts.Cash;
using Engine.Contracts.Sales;
using Engine.Core.Amounts;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlInvoiceStore(SqlScope scope) : IInvoiceStore
{
    public Task SaveAsync(Guid documentId, InvoiceState state, Money due, DateTimeOffset at, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO invoice_states (document_id, business_id, site_id, state, due_paisa, changed_at) VALUES (@id, @business, @site, @state, @due, @at)
        ON CONFLICT (document_id) DO UPDATE SET state = excluded.state, due_paisa = excluded.due_paisa, changed_at = excluded.changed_at
        """,
        cancel, ("id", documentId), ("business", scope.BusinessId), ("site", scope.SiteId), ("state", state.ToString()),
        ("due", SqlAmounts.ToPaisa(due)), ("at", SqlText.From(at)));

    public async Task<(InvoiceState State, Money Due)?> FindAsync(Guid documentId, CancellationToken cancel) =>
        (await scope.Session.QueryAsync<(InvoiceState, Money)?>(
            "SELECT state, due_paisa FROM invoice_states WHERE document_id = @id",
            r => (r.GetEnum<InvoiceState>(0), SqlAmounts.ToMoney(r.GetInt64(1))), cancel, ("id", documentId)).ConfigureAwait(false)).SingleOrDefault();

    public async Task AddPaymentsAsync(Guid documentId, IReadOnlyList<Payment> payments, EntryStamp stamp, CancellationToken cancel)
    {
        var position = (await ReadPaymentsAsync(documentId, cancel).ConfigureAwait(false)).Count;
        foreach (var payment in payments)
        {
            await scope.Session.ExecuteAsync(
                """
                INSERT INTO received_payments (document_id, position, business_id, site_id, business_date, method, amount_paisa, reference, received_at, user_id)
                VALUES (@id, @position, @business, @site, @date, @method, @amount, @reference, @at, @user)
                """,
                cancel, ("id", documentId), ("position", (long)position++), ("business", scope.BusinessId), ("site", scope.SiteId),
                ("date", SqlText.From(stamp.BusinessDate)), ("method", payment.Method.ToString()), ("amount", SqlAmounts.ToPaisa(new Money(payment.Amount))),
                ("reference", payment.Reference), ("at", SqlText.From(stamp.At)), ("user", stamp.UserId)).ConfigureAwait(false);
        }
    }

    public async Task<bool> WasPaidToAsync(Guid documentId, Guid userId, CancellationToken cancel) => (await scope.Session.QueryAsync(
        "SELECT COUNT(*) FROM received_payments WHERE business_id = @business AND site_id = @site AND document_id = @document AND user_id = @user",
        r => r.GetInt64(0), cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("document", documentId), ("user", userId)).ConfigureAwait(false)).Single() > 0;

    public async Task<IReadOnlyList<Payment>> ReadPaymentsAsync(Guid documentId, CancellationToken cancel) => await scope.Session.QueryAsync(
        "SELECT method, amount_paisa, reference FROM received_payments WHERE document_id = @id ORDER BY position",
        r => new Payment(r.GetEnum<PaymentMethod>(0), SqlAmounts.ToMoney(r.GetInt64(1)).Amount, r.GetStringOrNull(2)), cancel, ("id", documentId)).ConfigureAwait(false);

    public async Task<IReadOnlyList<DueInvoice>> ReadDueAsync(CancellationToken cancel) => await scope.Session.QueryAsync(
        """
        SELECT d.document_id, d.order_id, d.invoice_number, s.due_paisa, d.completed_at, d.operator_id
        FROM invoice_states s JOIN documents d ON d.document_id = s.document_id
        WHERE s.business_id = @business AND s.site_id = @site AND s.state = 'Due' ORDER BY d.completed_at, d.invoice_number
        """,
        r => new DueInvoice(
            r.GetGuid(0), r.GetGuidOrNull(1), r.GetString(2), SqlAmounts.ToMoney(r.GetInt64(3)).Amount, SqlText.ToTime(r.GetString(4)), r.GetGuid(5), []),
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId)).ConfigureAwait(false);
}
