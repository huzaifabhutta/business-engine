using System.Data.Common;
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
            Read, cancel, ("business", scope.BusinessId), ("id", contactId)).ConfigureAwait(false);
        return found.Count == 0 ? null : found[0];
    }

    public async Task<IReadOnlyList<Contact>> SearchAsync(string text, int limit, CancellationToken cancel)
    {
        var words = SearchCondition.From(text);
        return words.Values.Count == 0 ? [] : await scope.Session.QueryAsync(
            $"SELECT contact_id, name, phone FROM contacts WHERE business_id = @business{words.Sql} ORDER BY search_text, contact_id LIMIT @limit",
            Read, cancel, [("business", scope.BusinessId), ("limit", (long)limit), .. words.Values]).ConfigureAwait(false);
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

    public async Task<IReadOnlyList<string>> ListDebtorsAsync(int limit, CancellationToken cancel) => await scope.Session.QueryAsync(
        """
        SELECT c.name FROM contacts c
        JOIN (SELECT contact_id, SUM(change_paisa) AS owed FROM customer_entries WHERE business_id = @business GROUP BY contact_id) e
          ON e.contact_id = c.contact_id
        WHERE c.business_id = @business AND e.owed > 0
        ORDER BY c.name LIMIT @limit
        """,
        r => r.GetString(0), cancel, ("business", scope.BusinessId), ("limit", (long)limit)).ConfigureAwait(false);

    public async Task<Guid?> FindDebtorAsync(Guid documentId, CancellationToken cancel)
    {
        var found = await scope.Session.QueryAsync(
            "SELECT contact_id FROM customer_entries WHERE business_id = @business AND document_id = @document LIMIT 1",
            r => r.GetGuid(0), cancel, ("business", scope.BusinessId), ("document", documentId)).ConfigureAwait(false);
        return found.Count == 0 ? null : found[0];
    }

    private static Contact Read(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetStringOrNull(2));
}
