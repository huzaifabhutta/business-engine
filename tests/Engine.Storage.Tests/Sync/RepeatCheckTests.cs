using Engine.Storage.Sql;
using Engine.Storage.Sync;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Sync;

public sealed class RepeatCheckTests(PostgresServer server)
{
    /// <summary>
    /// For each finished record that a site sends, the cloud asks whether it has it already. Another index that also begins with the business and the
    /// site looks just as good to a database that knows nothing about its rows yet, and then every record is compared with all the earlier ones.
    /// </summary>
    [Fact]
    public async Task The_cloud_finds_a_finished_record_by_its_key_and_reads_no_others()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Postgres, server);

        // With a few entries, every way is as good as the other.
        await till.Site.Raw.ExecuteAsync(
            """
            INSERT INTO audit_entries (business_id, site_id, node_id, sequence, written_at, user_id, device_id, command_id, action, details_json, previous_fingerprint)
            SELECT a.business_id, a.site_id, a.node_id, 1000 + n, a.written_at, a.user_id, a.device_id, a.command_id, a.action, a.details_json, a.previous_fingerprint
            FROM (SELECT * FROM audit_entries LIMIT 1) a, generate_series(1, 10000) n
            """,
            till.Site.Business);
        await using var connection = await till.Site.Raw.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync(TestContext.Current.CancellationToken);
        var session = new SqlSession(connection, transaction);
        await session.ExecuteAsync("SET LOCAL enable_seqscan = off", TestContext.Current.CancellationToken);
        var tables = await CloudTable.ReadAsync(session, SyncedTables.Engine, TestContext.Current.CancellationToken);

        // A site has one or two computers, so there is nothing to read through.
        var finished = tables.Values.Where(t => !t.IsOpen && t.Name != "site_nodes").ToArray();
        Assert.Contains(finished, t => t.Name == "audit_entries");
        var wrong = new List<string>();
        foreach (var table in finished)
        {
            var plan = string.Join('\n', await session.QueryAsync(
                $"EXPLAIN {table.Save([.. table.Columns])}", r => r.GetString(0), TestContext.Current.CancellationToken, ("rows", "[]")));
            if (!plan.Contains($"{table.Name}_pkey on {table.Name}", StringComparison.Ordinal)) wrong.Add($"{table.Name} is not looked up by its key:\n{plan}");
        }

        Assert.True(wrong.Count == 0, string.Join("\n\n", wrong));
    }
}
