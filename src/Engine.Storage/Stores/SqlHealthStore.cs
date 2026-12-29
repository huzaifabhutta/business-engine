using Engine.Core.Health;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlHealthStore(SqlScope scope) : IHealthStore
{
    public async Task<SiteCondition> ReadAsync(CancellationToken cancel)
    {
        (string, object?)[] site = [("business", scope.BusinessId), ("site", scope.SiteId), ("node", scope.NodeId)];
        var computers = await scope.Session.QueryAsync(
            """
            SELECT program_version, free_bytes, last_backup_at, backup_problem, error_count FROM site_health
            WHERE business_id = @business AND site_id = @site AND node_id = @node
            """,
            r => new ComputerCondition(r.GetString(0), r.IsDBNull(1) ? null : r.GetInt64(1), ReadTime(r.GetStringOrNull(2)), r.GetStringOrNull(3), r.GetInt64(4)),
            cancel, site).ConfigureAwait(false);
        var conditions = await scope.Session.QueryAsync(
            """
            SELECT COALESCE(
                (SELECT started_at FROM site_nodes WHERE business_id = @business AND site_id = @site AND node_id = @node AND number_code <> ''),
                (SELECT MIN(applied_at) FROM site_settings WHERE business_id = @business AND site_id = @site)),
              (SELECT COUNT(*) FROM sync_state WHERE business_id = @business AND site_id = @site),
              (SELECT last_success_at FROM sync_state WHERE business_id = @business AND site_id = @site),
              (SELECT problem FROM sync_state WHERE business_id = @business AND site_id = @site)
            """,
            r => new SiteCondition(SqlText.ToTime(r.GetString(0)), computers.SingleOrDefault(), r.GetInt64(1) > 0, ReadTime(r.GetStringOrNull(2)), r.GetStringOrNull(3)),
            cancel, site).ConfigureAwait(false);
        return conditions.Single();
    }

    /// <summary>Writes down what the program sees now, in the place of what it saw before.</summary>
    public static Task<int> NoteAsync(SqlSession session, Guid businessId, Guid siteId, Guid nodeId, ComputerCondition computer, DateTimeOffset now, CancellationToken cancel) =>
        session.ExecuteAsync(
            """
            INSERT INTO site_health (business_id, site_id, node_id, program_version, free_bytes, last_backup_at, backup_problem, error_count, noted_at)
            VALUES (@business, @site, @node, @version, @free, @backup, @problem, @errors, @now)
            ON CONFLICT (business_id, site_id, node_id) DO UPDATE SET program_version = excluded.program_version, free_bytes = excluded.free_bytes,
              last_backup_at = excluded.last_backup_at, backup_problem = excluded.backup_problem, error_count = excluded.error_count, noted_at = excluded.noted_at
            """,
            cancel, ("business", businessId), ("site", siteId), ("node", nodeId), ("version", computer.ProgramVersion), ("free", computer.FreeBytes),
            ("backup", computer.LastBackupAt is { } at ? SqlText.From(at) : null), ("problem", computer.BackupProblem), ("errors", computer.ErrorCount), ("now", SqlText.From(now)));

    private static DateTimeOffset? ReadTime(string? text) => text is null ? null : SqlText.ToTime(text);
}
