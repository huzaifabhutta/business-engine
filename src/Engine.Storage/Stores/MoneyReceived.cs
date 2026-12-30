namespace Engine.Storage.Stores;

/// <summary>Where the money is: with the document if it was paid when it was made, and on its own if the invoice came first.</summary>
internal static class MoneyReceived
{
    /// <summary>
    /// A table "money" with site_id, business_date, received_at, document_id, kind, invoice_number, position, method, amount_paisa and reference.
    /// </summary>
    /// <param name="condition">Which business, sites and days, as columns of "x".</param>
    /// <returns>The SQL for a FROM clause.</returns>
    public static string Where(string condition) =>
        $"""
        (SELECT x.site_id, x.business_date, x.completed_at AS received_at, x.document_id, x.kind, x.invoice_number, p.position, p.method, p.amount_paisa, p.reference
        FROM documents x JOIN document_payments p ON p.document_id = x.document_id
        WHERE {condition} AND NOT EXISTS (SELECT 1 FROM invoice_states s WHERE s.document_id = x.document_id)
        UNION ALL
        SELECT x.site_id, x.business_date, x.received_at, x.document_id, d.kind, d.invoice_number, x.position, x.method, x.amount_paisa, x.reference
        FROM received_payments x JOIN documents d ON d.document_id = x.document_id WHERE {condition}) AS money
        """;
}
