using System.Data.Common;
using System.Text.RegularExpressions;
using Engine.Storage.Schema;

namespace Engine.Storage.Tests.Schema;

public sealed class ProtectionTests(PostgresServer server)
{
    private const string Id = "00000000-0000-0000-0000-000000000001";

    private static IEnumerable<string> ProtectedTables =>
        StructureStep.Engine.SelectMany(s => Regex.Matches(s.Sql, @"^--@ protect (\w+)", RegexOptions.Multiline)).Select(m => m.Groups[1].Value);

    [Theory]
    [OnEachDatabase]
    public async Task Finished_records_cannot_be_changed_or_deleted(DatabaseKind kind)
    {
        await using var database = await RawDatabase.CreateAsync(kind, server);
        var business = new Guid(Id);
        await database.ExecuteAsync(InsertDocument, business);

        foreach (var sql in new[] { "UPDATE documents SET net_paisa = 1", "DELETE FROM documents" })
        {
            var refusal = await Assert.ThrowsAnyAsync<DbException>(() => database.ExecuteAsync(sql, business));
            Assert.Matches("protected|permission denied", refusal.Message);
        }

        Assert.Equal(200_00, await database.ReadAsync<long>("SELECT net_paisa FROM documents"));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Every_table_with_finished_records_is_protected(DatabaseKind kind)
    {
        await using var database = await RawDatabase.CreateAsync(kind, server);
        foreach (var table in ProtectedTables)
        {
            var sql = kind == DatabaseKind.Sqlite
                ? $"SELECT COUNT(*) FROM sqlite_master WHERE name IN ('{table}_refuse_update', '{table}_refuse_delete')"
                : $"SELECT 4 - COUNT(*) FROM information_schema.role_table_grants WHERE grantee = 'engine_app' AND table_name = '{table}'";
            Assert.True(await database.ReadAsync<int>(sql) == 2, $"{table} can be changed.");
        }
    }

    [Fact]
    public async Task Sqlite_keeps_a_log_and_waits_for_the_disk()
    {
        await using var database = await RawDatabase.CreateAsync(DatabaseKind.Sqlite, server);
        var opened = new SqliteDatabase(database.AppConnection, Guid.NewGuid(), TimeProvider.System, new SystemIdSource(TimeProvider.System));
        await opened.PrepareAsync([], CancellationToken.None);
        Assert.Equal(("wal", "2"), await opened.ReadSafetySettingsAsync(CancellationToken.None));

        // The same connection is used again and must not keep the setting of who had it before.
        var invented = new SqliteDatabase(database.AppConnection, Guid.NewGuid(), TimeProvider.System, new SystemIdSource(TimeProvider.System)) { WaitsForDisk = false };
        Assert.Equal(("wal", "0"), await invented.ReadSafetySettingsAsync(CancellationToken.None));
        Assert.Equal(("wal", "2"), await opened.ReadSafetySettingsAsync(CancellationToken.None));
    }

    private const string InsertDocument =
        $"""
        INSERT INTO documents (document_id, business_id, site_id, kind, operator_id, invoice_number, completed_at, business_date,
          header_json, is_test_mode, discount_basis, language, labels_json, discount_paisa, net_paisa, tax_paisa)
        VALUES ('{Id}', '{Id}', '{Id}', 'Sale', '{Id}', 'A-1-000001', '2026-12-28T10:00:00.0000000Z', '2026-12-28',
          '', 0, 'TaxAfterDiscount', 'en', '', 0, 20000, 3200)
        """;
}
