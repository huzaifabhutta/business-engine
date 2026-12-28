using System.Data.Common;
using Engine.Storage.Schema;
using Engine.Storage.Tests.Documents;

namespace Engine.Storage.Tests.Hard;

public sealed class TwoYearsTests(PostgresServer server)
{
    private const int Days = 730;
    private const int SalesPerDay = 150;
    private const int LinesPerSale = 3;

    /// <summary>Starts from the first structure, so every step added later is tested here too.</summary>
    [Theory]
    [OnEachDatabase]
    [Trait("Speed", "Slow")]
    public async Task Structure_changes_work_on_two_years_of_sales(DatabaseKind kind)
    {
        var raw = await RawDatabase.CreateAsync(kind, server, withStructure: false);
        await raw.UpdateAsync("engine", [StructureStep.Engine[0]]);
        await using var site = TestSite.On(raw);
        await FillAsync(raw, site);
        var before = await FiguresAsync(raw);
        Assert.Equal((Days * SalesPerDay, (long)Days * SalesPerDay * 60_000), before);

        var next = new StructureStep(
            StructureStep.Engine.Count + 1, "sample",
            "ALTER TABLE documents ADD COLUMN sample_note TEXT NOT NULL DEFAULT ''; CREATE INDEX documents_by_operator ON documents (business_id, operator_id);");
        await raw.UpdateAsync("engine", [.. StructureStep.Engine, next]);

        Assert.Equal(before, await FiguresAsync(raw));
        await Assert.ThrowsAnyAsync<DbException>(() => raw.ExecuteAsync("DELETE FROM documents", site.Business));

        site.Use(new RecordSaleHandler(site.Time, new NoticeList()));
        Assert.Equal("LHR-1-000001", await site.SendAsync(new RecordSale(Guid.NewGuid())));
    }

    private static async Task<(int Sales, long Net)> FiguresAsync(RawDatabase raw)
    {
        Assert.Equal(Days * SalesPerDay * LinesPerSale, await raw.ReadAsync<int>("SELECT COUNT(*) FROM document_lines"));
        return (await raw.ReadAsync<int>("SELECT COUNT(*) FROM documents"), await raw.ReadAsync<long>("SELECT SUM(net_paisa) FROM documents"));
    }

    private static async Task FillAsync(RawDatabase raw, TestSite site)
    {
        var (business, shop) = (Id(raw, site.Business), Id(raw, site.Site));
        var (text, date) = raw.Kind == DatabaseKind.Sqlite
            ? ("printf('%012X', {0})", $"date('2024-12-28', '+' || (s.i / {SalesPerDay}) || ' days')")
            : ("lpad(to_hex({0}), 12, '0')", $"to_char(DATE '2024-12-28' + s.i / {SalesPerDay}, 'YYYY-MM-DD')");
        string NewId(int group, string number)
        {
            var id = $"'0000000{group}-0000-7000-8000-' || {string.Format(System.Globalization.CultureInfo.InvariantCulture, text, number)}";
            return raw.Kind == DatabaseKind.Sqlite ? id : $"({id})::uuid";
        }

        var numbers = $"WITH RECURSIVE s(i) AS (SELECT 0 UNION ALL SELECT i + 1 FROM s WHERE i + 1 < {Days * SalesPerDay})";
        var sql =
            $"""
            INSERT INTO documents (document_id, business_id, site_id, kind, operator_id, invoice_number, completed_at, business_date,
              header_json, is_test_mode, discount_basis, language, labels_json, discount_paisa, net_paisa, tax_paisa)
            {numbers} SELECT {NewId(1, "s.i")}, {business}, {shop}, 'Sale', {business}, 'OLD-' || s.i, {date} || 'T10:00:00.0000000Z', {date},
              '', 0, 'TaxAfterDiscount', 'en', '', 0, 60000, 9600 FROM s;

            INSERT INTO document_payments (document_id, position, business_id, method, amount_paisa)
            {numbers} SELECT {NewId(1, "s.i")}, 0, {business}, 'Cash', 69600 FROM s;

            INSERT INTO events (node_id, sequence, event_id, business_id, site_id, type, version, occurred_at, business_date, payload_json)
            {numbers} SELECT {business}, s.i + 1, {NewId(2, "s.i")}, {business}, {shop}, 'sale.completed', 1, {date} || 'T10:00:00.0000000Z', {date}, '' FROM s;
            """;
        for (var line = 0; line < LinesPerSale; line++)
        {
            sql +=
                $"""

                INSERT INTO document_lines (document_id, position, business_id, line_id, item_id, name, quantity_thousandths, unit_price_paisa,
                  price_basis, discount_paisa, net_paisa, tax_paisa, tax_category, tax_rate_hundredths)
                {numbers} SELECT {NewId(1, "s.i")}, {line}, {business}, {NewId(3 + line, "s.i")}, {business}, 'Sample', 1000, 20000, 'ExcludesTax',
                  0, 20000, 3200, 'standard', 1600 FROM s;
                """;
        }

        await using var connection = await raw.OpenAsync(asOwner: true);
        await using var transaction = await connection.BeginTransactionAsync();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandTimeout = 60;
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
        await transaction.CommitAsync();
    }

    private static string Id(RawDatabase raw, Guid id) =>
        raw.Kind == DatabaseKind.Sqlite ? $"'{id.ToString().ToUpperInvariant()}'" : $"'{id}'::uuid";
}
