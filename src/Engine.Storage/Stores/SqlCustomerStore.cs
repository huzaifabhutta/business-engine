using System.Data.Common;
using Engine.Contracts.Customers;
using Engine.Contracts.Sales;
using Engine.Core.Amounts;
using Engine.Runtime.Customers;
using Engine.Runtime.Items;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

/// <summary>The customers belong to the business, and what they bought and owe to the site where that happened.</summary>
internal sealed class SqlCustomerStore(SqlScope scope) : ICustomerStore
{
    public Task SaveAsync(Contact contact, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO contacts (contact_id, business_id, name, phone, search_text, credit_limit_paisa) VALUES (@id, @business, @name, @phone, @search, @limit)
        ON CONFLICT (contact_id) DO UPDATE SET name = excluded.name, phone = excluded.phone, search_text = excluded.search_text,
          credit_limit_paisa = excluded.credit_limit_paisa
        """,
        cancel, ("id", contact.ContactId), ("business", scope.BusinessId), ("name", contact.Name), ("phone", contact.Phone),
        ("search", SearchText.From($"{contact.Name} {contact.Phone}")), ("limit", contact.CreditLimit is { } limit ? SqlAmounts.ToPaisa(limit) : null));

    public async Task<Contact?> FindAsync(Guid contactId, CancellationToken cancel)
    {
        var found = await scope.Session.QueryAsync(
            "SELECT contact_id, name, phone, credit_limit_paisa FROM contacts WHERE business_id = @business AND contact_id = @id",
            Read, cancel, ("business", scope.BusinessId), ("id", contactId)).ConfigureAwait(false);
        return found.Count == 0 ? null : found[0];
    }

    public async Task<IReadOnlyList<Contact>> SearchAsync(string text, int limit, CancellationToken cancel)
    {
        var words = SearchCondition.From(text);
        return words.Values.Count == 0 ? [] : await scope.Session.QueryAsync(
            $"SELECT contact_id, name, phone, credit_limit_paisa FROM contacts WHERE business_id = @business{words.Sql} ORDER BY search_text, contact_id LIMIT @limit",
            Read, cancel, [("business", scope.BusinessId), ("limit", (long)limit), .. words.Values]).ConfigureAwait(false);
    }

    public Task AddAsync(CustomerEntry entry, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO customer_entries (entry_id, business_id, site_id, contact_id, kind, change_paisa, method, reference,
          document_id, occurred_at, business_date, user_id)
        VALUES (@entry, @business, @site, @contact, @kind, @change, @method, @reference, @document, @at, @date, @user)
        """,
        cancel, [.. scope.NewEntry(entry.Stamp, entry.EntryId), ("contact", entry.ContactId), ("kind", entry.Kind.ToString()),
        ("change", SqlAmounts.ToPaisa(entry.Change)), ("method", entry.Method?.ToString()),
        ("reference", entry.Reference), ("document", entry.DocumentId)]);

    public async Task<Money> BalanceAsync(Guid contactId, CancellationToken cancel) => (await scope.Session.QueryAsync(
        $"SELECT {SqlAmounts.Sum("change_paisa")} FROM customer_entries WHERE business_id = @business AND site_id = @site AND contact_id = @contact",
        r => SqlAmounts.ToMoney(r.GetInt64(0)), cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("contact", contactId)).ConfigureAwait(false)).Single();

    public async Task<IReadOnlyList<string>> ListDebtorsAsync(int limit, CancellationToken cancel) => await scope.Session.QueryAsync(
        """
        SELECT c.name FROM contacts c
        JOIN (SELECT contact_id, SUM(change_paisa) AS owed FROM customer_entries WHERE business_id = @business AND site_id = @site GROUP BY contact_id) e
          ON e.contact_id = c.contact_id
        WHERE c.business_id = @business AND e.owed > 0
        ORDER BY c.name LIMIT @limit
        """,
        r => r.GetString(0), cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("limit", (long)limit)).ConfigureAwait(false);

    public Task<IReadOnlyList<CustomerSummary>> ListAsync(ListCustomers query, int limit, CancellationToken cancel)
    {
        var words = SearchCondition.From(query.Text);
        var after = query.After is null ? string.Empty
            : " AND (search_text, contact_id) > (SELECT search_text, contact_id FROM contacts WHERE business_id = @business AND contact_id = @after)";
        var owing = query.IsOwing
            ? $" AND (SELECT {SqlAmounts.Sum("e.change_paisa")} FROM customer_entries e WHERE e.business_id = @business AND e.site_id = @site AND e.contact_id = contacts.contact_id) > 0" : string.Empty;
        return SummariseAsync(
            $"{words.Sql}{after}{owing} ORDER BY search_text, contact_id LIMIT @limit", cancel,
            [("limit", (long)limit), .. words.Values, .. query.After is { } last ? [("after", (object?)last)] : Array.Empty<(string, object?)>()]);
    }

    public async Task<CustomerSummary?> SummariseAsync(Guid contactId, CancellationToken cancel) =>
        (await SummariseAsync(" AND contact_id = @contact", cancel, ("contact", contactId)).ConfigureAwait(false)).SingleOrDefault();

    public async Task<Money> TotalOwedAsync(CancellationToken cancel) => (await scope.Session.QueryAsync(
        $"""
        SELECT {SqlAmounts.Sum("owed")} FROM (
          SELECT SUM(change_paisa) AS owed FROM customer_entries WHERE business_id = @business AND site_id = @site GROUP BY contact_id) sums
        WHERE owed > 0
        """,
        r => SqlAmounts.ToMoney(r.GetInt64(0)), cancel, ("business", scope.BusinessId), ("site", scope.SiteId)).ConfigureAwait(false)).Single();

    public async Task<IReadOnlyList<AccountEntry>> ReadAccountAsync(Guid contactId, AccountPosition? after, int limit, CancellationToken cancel)
    {
        var older = after is null ? string.Empty : "WHERE at < @at OR (at = @at AND entry_id < @last)";
        (string, object?)[] place = after is null ? [] : [("at", SqlText.From(after.At)), ("last", after.EntryId)];
        return await scope.Session.QueryAsync(
            $"""
            WITH bought AS ({Bought("= @contact")}),
            entries AS (
              SELECT d.document_id AS entry_id, CASE d.kind WHEN 'Sale' THEN 'Sale' ELSE 'Return' END AS kind, d.completed_at AS at,
                d.invoice_number AS invoice_number, CAST(NULL AS TEXT) AS method, CAST(NULL AS TEXT) AS reference, {SignedTotal} AS amount,
                (SELECT {SqlAmounts.Sum("e.change_paisa")} FROM customer_entries e
                  WHERE e.business_id = @business AND e.contact_id = @contact AND e.document_id = d.document_id) AS change
              FROM bought b JOIN documents d ON d.document_id = b.document_id WHERE {IsNotCancelled}
              UNION ALL
              SELECT entry_id, 'Payment', occurred_at, NULL, method, reference, -change_paisa, change_paisa
              FROM customer_entries WHERE business_id = @business AND site_id = @site AND contact_id = @contact AND document_id IS NULL),
            account AS (
              SELECT entries.*, CAST(SUM(change) OVER (ORDER BY at, entry_id) AS BIGINT) AS balance FROM entries)
            SELECT entry_id, kind, at, invoice_number, method, reference, amount, change, balance FROM account {older}
            ORDER BY at DESC, entry_id DESC LIMIT @limit
            """,
            r => new AccountEntry(
                r.GetGuid(0), r.GetEnum<AccountEntryKind>(1), SqlText.ToTime(r.GetString(2)), r.GetStringOrNull(3), r.IsDBNull(4) ? null : r.GetEnum<PaymentMethod>(4),
                r.GetStringOrNull(5), SqlAmounts.ToMoney(r.GetInt64(6)).Amount, SqlAmounts.ToMoney(r.GetInt64(7)).Amount, SqlAmounts.ToMoney(r.GetInt64(8)).Amount),
            cancel, [("business", scope.BusinessId), ("site", scope.SiteId), ("contact", contactId), ("limit", (long)limit), .. place]).ConfigureAwait(false);
    }

    public async Task<CustomerPayment?> FindPaymentAsync(Guid paymentId, CancellationToken cancel)
    {
        var found = await scope.Session.QueryAsync(
            $"""
            SELECT p.contact_id, p.method, p.reference, -p.change_paisa, p.occurred_at, p.business_date, p.user_id,
              (SELECT {SqlAmounts.Sum("e.change_paisa")} FROM customer_entries e WHERE e.business_id = @business AND e.site_id = @site AND e.contact_id = p.contact_id
                AND (e.occurred_at < p.occurred_at OR (e.occurred_at = p.occurred_at AND e.entry_id <= p.entry_id)))
            FROM customer_entries p WHERE p.business_id = @business AND p.site_id = @site AND p.entry_id = @id AND p.kind = 'Payment'
            """,
            r => new CustomerPayment(
                r.GetGuid(0), r.GetEnum<PaymentMethod>(1), r.GetStringOrNull(2), SqlAmounts.ToMoney(r.GetInt64(3)), SqlText.ToTime(r.GetString(4)),
                SqlText.ToDate(r.GetString(5)), r.GetGuid(6), SqlAmounts.ToMoney(r.GetInt64(7))),
            cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("id", paymentId)).ConfigureAwait(false);
        return found.Count == 0 ? null : found[0];
    }

    public async Task<Guid?> FindDebtorAsync(Guid documentId, CancellationToken cancel)
    {
        var found = await scope.Session.QueryAsync(
            "SELECT contact_id FROM customer_entries WHERE business_id = @business AND site_id = @site AND document_id = @document LIMIT 1",
            r => r.GetGuid(0), cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("document", documentId)).ConfigureAwait(false);
        return found.Count == 0 ? null : found[0];
    }

    /// <summary>An invoice that was cancelled before anybody paid it was never bought, and its credit note gave nothing back.</summary>
    private const string IsNotCancelled =
        "NOT EXISTS (SELECT 1 FROM invoice_states s WHERE s.document_id IN (d.document_id, d.original_document_id) AND s.state = 'Cancelled')";

    private const string SignedTotal = "CASE d.kind WHEN 'Sale' THEN d.net_paisa + d.tax_paisa ELSE -(d.net_paisa + d.tax_paisa) END";

    /// <summary>
    /// The documents of some customers. Whoever bought something on credit is known from there, also when the invoice was printed before anybody
    /// knew them.
    /// </summary>
    private static string Bought(string whom) =>
        $"""
        SELECT contact_id, document_id FROM documents WHERE business_id = @business AND site_id = @site AND contact_id {whom}
        UNION SELECT contact_id, document_id FROM customer_entries WHERE business_id = @business AND site_id = @site AND contact_id {whom} AND document_id IS NOT NULL
        """;

    private async Task<IReadOnlyList<CustomerSummary>> SummariseAsync(string which, CancellationToken cancel, params (string, object?)[] values) =>
        await scope.Session.QueryAsync(
            $"""
            WITH chosen AS (SELECT contact_id, name, phone, credit_limit_paisa, search_text FROM contacts WHERE business_id = @business{which}),
            bought AS ({Bought("IN (SELECT contact_id FROM chosen)")}),
            sums AS (
              SELECT b.contact_id, SUM(CASE d.kind WHEN 'Sale' THEN 1 ELSE 0 END) AS sales,
                SUM(CASE d.kind WHEN 'Sale' THEN d.net_paisa ELSE -d.net_paisa END) AS net, MAX(CASE d.kind WHEN 'Sale' THEN d.completed_at END) AS last_at
              FROM bought b JOIN documents d ON d.document_id = b.document_id WHERE {IsNotCancelled} GROUP BY b.contact_id)
            SELECT c.contact_id, c.name, c.phone,
              (SELECT {SqlAmounts.Sum("e.change_paisa")} FROM customer_entries e WHERE e.business_id = @business AND e.site_id = @site AND e.contact_id = c.contact_id),
              c.credit_limit_paisa, CAST(COALESCE(s.sales, 0) AS BIGINT), CAST(COALESCE(s.net, 0) AS BIGINT), s.last_at
            FROM chosen c LEFT JOIN sums s ON s.contact_id = c.contact_id ORDER BY c.search_text, c.contact_id
            """,
            r => new CustomerSummary(
                r.GetGuid(0), r.GetString(1), r.GetStringOrNull(2), SqlAmounts.ToMoney(r.GetInt64(3)).Amount, ToLimit(r, 4)?.Amount, (int)r.GetInt64(5),
                SqlAmounts.ToMoney(r.GetInt64(6)).Amount, r.IsDBNull(7) ? null : SqlText.ToTime(r.GetString(7))),
            cancel, [("business", scope.BusinessId), ("site", scope.SiteId), .. values]).ConfigureAwait(false);

    private static Contact Read(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetStringOrNull(2)) { CreditLimit = ToLimit(r, 3) };

    private static Money? ToLimit(DbDataReader r, int column) => r.IsDBNull(column) ? null : SqlAmounts.ToMoney(r.GetInt64(column));
}
