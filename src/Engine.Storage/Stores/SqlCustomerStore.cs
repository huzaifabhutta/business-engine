using Engine.Core.Amounts;
using Engine.Runtime.Customers;
using Engine.Runtime.Items;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlCustomerStore(SqlScope scope) : ICustomerStore
{
    public Task SaveAsync(Contact contact, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO contacts (contact_id, business_id, name, phone, search_text) VALUES (@id, @business, @name, @phone, @search)
        ON CONFLICT (contact_id) DO UPDATE SET name = excluded.name, phone = excluded.phone, search_text = excluded.search_text
        """,
        cancel, ("id", contact.ContactId), ("business", scope.BusinessId), ("name", contact.Name), ("phone", contact.Phone),
        ("search", SearchText.From($"{contact.Name} {contact.Phone}")));

    public async Task<Contact?> FindAsync(Guid contactId, CancellationToken cancel)
    {
        var found = await scope.Session.QueryAsync(
            "SELECT contact_id, name, phone FROM contacts WHERE business_id = @business AND contact_id = @id",
            r => new Contact(r.GetGuid(0), r.GetString(1), r.GetStringOrNull(2)),
            cancel, ("business", scope.BusinessId), ("id", contactId)).ConfigureAwait(false);
        return found.Count == 0 ? null : found[0];
    }

    public Task AddAsync(CustomerEntry entry, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO customer_entries (entry_id, business_id, site_id, contact_id, kind, change_paisa, method, reference,
          document_id, occurred_at, business_date, user_id)
        VALUES (@entry, @business, @site, @contact, @kind, @change, @method, @reference, @document, @at, @date, @user)
        """,
        cancel, [.. scope.NewEntry(entry.Stamp), ("contact", entry.ContactId), ("kind", entry.Kind.ToString()),
        ("change", SqlAmounts.ToPaisa(entry.Change)), ("method", entry.Method?.ToString()),
        ("reference", entry.Reference), ("document", entry.DocumentId)]);

    public async Task<Money> BalanceAsync(Guid contactId, CancellationToken cancel) => (await scope.Session.QueryAsync(
        $"SELECT {SqlAmounts.Sum("change_paisa")} FROM customer_entries WHERE business_id = @business AND contact_id = @contact",
        r => SqlAmounts.ToMoney(r.GetInt64(0)), cancel, ("business", scope.BusinessId), ("contact", contactId)).ConfigureAwait(false)).Single();

    public async Task<Guid?> FindDebtorAsync(Guid documentId, CancellationToken cancel)
    {
        var found = await scope.Session.QueryAsync(
            "SELECT contact_id FROM customer_entries WHERE business_id = @business AND document_id = @document LIMIT 1",
            r => r.GetGuid(0), cancel, ("business", scope.BusinessId), ("document", documentId)).ConfigureAwait(false);
        return found.Count == 0 ? null : found[0];
    }
}
