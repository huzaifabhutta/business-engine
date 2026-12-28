using System.Data.Common;
using Engine.Storage.Sql;

namespace Engine.Storage.Sync;

/// <summary>Lets SQLite itself write down every changed row, so that no part of the program can forget it.</summary>
internal static class OutboxTriggers
{
    /// <summary>Adds what is missing. A table that got a new column gets new triggers.</summary>
    /// <param name="connection">An open connection that may change the structure.</param>
    /// <param name="tables">The tables to send.</param>
    /// <param name="cancel">Stops between tables.</param>
    public static async Task UpdateAsync(DbConnection connection, IReadOnlyList<string> tables, CancellationToken cancel)
    {
        var transaction = await connection.BeginTransactionAsync(cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            var session = new SqlSession(connection, transaction);
            var known = (await session.QueryAsync(
                "SELECT name, sql FROM sqlite_master WHERE type = 'trigger'", r => (Name: r.GetString(0), Sql: r.GetString(1)), cancel).ConfigureAwait(false))
                .ToDictionary(t => t.Name, t => t.Sql);
            foreach (var table in tables)
            {
                var columns = await ReadColumnsAsync(session, table, cancel).ConfigureAwait(false);
                foreach (var (change, row, isRemoved) in new[] { ("INSERT", "NEW", 0), ("UPDATE", "NEW", 0), ("DELETE", "OLD", 1) })
                {
                    var name = $"{table}_send_{change.ToLowerInvariant()}";
                    var sql =
                        $"""
                        CREATE TRIGGER {name} AFTER {change} ON {table} BEGIN
                          INSERT INTO outbox (business_id, site_id, number, table_name, is_removed, row_json, is_end)
                          SELECT s.business_id, s.site_id,
                            COALESCE((SELECT o.number FROM outbox o WHERE o.business_id = s.business_id AND o.site_id = s.site_id ORDER BY o.number DESC LIMIT 1), 0) + 1,
                            '{table}', {isRemoved}, {RowAsJson(columns, $"{row}.")}, 0
                          FROM sync_state s;
                        END
                        """;
                    if (known.GetValueOrDefault(name) == sql) continue;
                    await session.ExecuteAsync($"DROP TRIGGER IF EXISTS {name}; {sql};", cancel).ConfigureAwait(false);
                }
            }

            await transaction.CommitAsync(cancel).ConfigureAwait(false);
        }
    }

    /// <summary>Reads the names of all columns.</summary>
    public static Task<List<string>> ReadColumnsAsync(SqlSession session, string table, CancellationToken cancel) =>
        session.QueryAsync("SELECT name FROM pragma_table_info(@table) ORDER BY cid", r => r.GetString(0), cancel, ("table", table));

    /// <summary>Reads the names of all columns that hold numbers.</summary>
    public static Task<List<string>> ReadNumbersAsync(SqlSession session, string table, CancellationToken cancel) =>
        session.QueryAsync("SELECT name FROM pragma_table_info(@table) WHERE type = 'BIGINT' ORDER BY cid", r => r.GetString(0), cancel, ("table", table));

    /// <summary>SQL for a whole row as JSON.</summary>
    public static string RowAsJson(IEnumerable<string> columns, string prefix) =>
        $"json_object({string.Join(", ", columns.Select(c => $"'{c}', {prefix}{c}"))})";
}
