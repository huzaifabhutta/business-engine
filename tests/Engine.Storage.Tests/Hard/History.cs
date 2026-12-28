namespace Engine.Storage.Tests.Hard;

/// <summary>Many old sales, put straight into the database.</summary>
/// <param name="First">The first business day.</param>
/// <param name="Days">How many days.</param>
/// <param name="SalesPerDay">How many sales on each.</param>
internal sealed record History(DateOnly First, int Days, int SalesPerDay)
{
    public const int LinesPerSale = 3;

    public static History TwoYears { get; } = new(new DateOnly(2024, 12, 28), 730, 150);

    public int Sales => Days * SalesPerDay;

    public DateOnly Last => First.AddDays(Days - 1);

    /// <summary>Adds sales with their lines, payments and events.</summary>
    public async Task FillAsync(RawDatabase raw, Guid businessId, Guid siteId)
    {
        var (business, shop) = (Id(raw, businessId), Id(raw, siteId));
        var date = Date(raw);
        var sql =
            $"""
            INSERT INTO documents (document_id, business_id, site_id, kind, operator_id, invoice_number, completed_at, business_date,
              header_json, is_test_mode, discount_basis, language, labels_json, discount_paisa, net_paisa, tax_paisa)
            {Numbers} SELECT {NewId(raw, 1, "s.i")}, {business}, {shop}, 'Sale', {business}, 'OLD-' || s.i, {date} || 'T10:00:00.0000000Z', {date},
              '', 0, 'TaxAfterDiscount', 'en', '', 0, 60000, 9600 FROM s;

            INSERT INTO document_payments (document_id, position, business_id, method, amount_paisa)
            {Numbers} SELECT {NewId(raw, 1, "s.i")}, 0, {business}, 'Cash', 69600 FROM s;

            INSERT INTO events (node_id, sequence, event_id, business_id, site_id, type, version, occurred_at, business_date, payload_json)
            {Numbers} SELECT {business}, s.i + 1, {NewId(raw, 2, "s.i")}, {business}, {shop}, 'sale.completed', 1, {date} || 'T10:00:00.0000000Z', {date}, '' FROM s;
            """;
        for (var line = 0; line < LinesPerSale; line++)
        {
            sql +=
                $"""

                INSERT INTO document_lines (document_id, position, business_id, line_id, item_id, name, quantity_thousandths, unit_price_paisa,
                  price_basis, discount_paisa, net_paisa, tax_paisa, tax_category, tax_rate_hundredths)
                {Numbers} SELECT {NewId(raw, 1, "s.i")}, {line}, {business}, {NewId(raw, 3 + line, "s.i")}, {business}, 'Sample', 1000, 20000, 'ExcludesTax',
                  0, 20000, 3200, 'standard', 1600 FROM s;
                """;
        }

        await RunAsync(raw, sql);
    }

    /// <summary>Adds what the later structure steps brought: cash, stock, receipts, commands and closed days. The last day stays open.</summary>
    public Task FillEntriesAsync(RawDatabase raw, Guid businessId, Guid siteId, Guid itemId)
    {
        var (business, shop, item, date) = (Id(raw, businessId), Id(raw, siteId), Id(raw, itemId), Date(raw));
        return RunAsync(raw,
            $"""
            INSERT INTO cash_entries (entry_id, business_id, site_id, holder_id, kind, amount_paisa, document_id, occurred_at, business_date, user_id)
            {Numbers} SELECT {NewId(raw, 1, "s.i")}, {business}, {shop}, {shop}, 'Sale', 69600, {NewId(raw, 1, "s.i")}, {date} || 'T10:00:00.0000000Z', {date}, {business} FROM s;

            INSERT INTO stock_entries (entry_id, business_id, site_id, item_id, location, change_thousandths, kind, document_id, occurred_at, business_date, user_id)
            {Numbers} SELECT {NewId(raw, 1, "s.i")}, {business}, {shop}, {item}, 'main', -1000, 'Sale', {NewId(raw, 1, "s.i")}, {date} || 'T10:00:00.0000000Z', {date}, {business} FROM s;

            INSERT INTO receipt_issues (document_id, copy_number, business_id, site_id, medium, issued_at, business_date, user_id)
            {Numbers} SELECT {NewId(raw, 1, "s.i")}, 1, {business}, {shop}, 'Paper', {date} || 'T10:00:00.0000000Z', {date}, {business} FROM s;

            INSERT INTO commands (command_id, business_id, site_id, device_id, user_id, type, fingerprint, result_json, completed_at)
            {Numbers} SELECT {NewId(raw, 1, "s.i")}, {business}, {shop}, {shop}, {business}, 'old', '', '', {date} || 'T10:00:00.0000000Z' FROM s;

            INSERT INTO day_closings (business_id, site_id, business_date, closed_at, user_id)
            SELECT business_id, site_id, business_date, business_date || 'T20:00:00.0000000Z', business_id FROM documents WHERE business_id = {business} AND business_date < '{Last:yyyy-MM-dd}' GROUP BY business_id, site_id, business_date;
            """);
    }

    private string Numbers => $"WITH RECURSIVE s(i) AS (SELECT 0 UNION ALL SELECT i + 1 FROM s WHERE i + 1 < {Sales})";

    private string Date(RawDatabase raw) => raw.Kind == DatabaseKind.Sqlite
        ? $"date('{First:yyyy-MM-dd}', '+' || (s.i / {SalesPerDay}) || ' days')"
        : $"to_char(DATE '{First:yyyy-MM-dd}' + s.i / {SalesPerDay}, 'YYYY-MM-DD')";

    private static string NewId(RawDatabase raw, int group, string number) => raw.Kind == DatabaseKind.Sqlite
        ? $"'0000000{group}-0000-7000-8000-' || printf('%012X', {number})"
        : $"('0000000{group}-0000-7000-8000-' || lpad(to_hex({number}), 12, '0'))::uuid";

    private static async Task RunAsync(RawDatabase raw, string sql)
    {
        await using var connection = await raw.OpenAsync(asOwner: true);
        await using var transaction = await connection.BeginTransactionAsync();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandTimeout = 60;
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
        await transaction.CommitAsync();
    }

    private static string Id(RawDatabase raw, Guid id) => raw.Kind == DatabaseKind.Sqlite ? $"'{raw.Id(id)}'" : $"'{raw.Id(id)}'::uuid";
}
