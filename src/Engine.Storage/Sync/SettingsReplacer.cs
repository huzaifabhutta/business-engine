using Engine.Runtime.Settings;
using Engine.Storage.Sql;
using Engine.Storage.Stores;

namespace Engine.Storage.Sync;

/// <summary>Puts the settings of the cloud into the tables of a site.</summary>
internal static class SettingsReplacer
{
    private const string OfThisSite = "business_id = @business AND site_id = @site";

    /// <summary>Replaces the rows, and notes the version.</summary>
    /// <returns>The version that the site had before.</returns>
    public static async Task<long> ReplaceAsync(SqlScope scope, SettingsDownload download, CancellationToken cancel)
    {
        var session = scope.Session;
        (string, object?)[] site = [("business", scope.BusinessId), ("site", scope.SiteId)];
        var before = await session.QueryAsync($"SELECT settings_version FROM sync_state WHERE {OfThisSite}", r => r.GetInt64(0), cancel, site)
            .ConfigureAwait(false);
        if (before.Count == 0) throw new InvalidOperationException("Only a site that sends to the cloud can receive settings.");
        if (!download.IsComplete && download.Version < before[0]) throw new InvalidOperationException("These settings are older than those of the site.");

        await session.ExecuteAsync(
            $"""
            UPDATE sync_state SET is_receiving = 1, settings_version = @version,
              settings_completed_at = CASE WHEN @complete = 1 THEN @now ELSE settings_completed_at END
            WHERE {OfThisSite}
            """,
            cancel, [.. site, ("version", download.Version), ("complete", download.IsComplete ? 1L : 0L), ("now", SqlText.From(scope.Time.GetUtcNow()))])
            .ConfigureAwait(false);
        foreach (var table in scope.SettingsTables) await ReplaceAsync(session, table, download, site, cancel).ConfigureAwait(false);
        await session.ExecuteAsync($"UPDATE sync_state SET is_receiving = 0 WHERE {OfThisSite}", cancel, site).ConfigureAwait(false);
        return before[0];
    }

    private static async Task ReplaceAsync(
        SqlSession session, string table, SettingsDownload download, (string, object?)[] site, CancellationToken cancel)
    {
        var rows = download.Rows.Where(r => r.Table == table).ToArray();
        var columns = await OutboxTriggers.ReadColumnsAsync(session, table, cancel).ConfigureAwait(false);

        // All versions of the settings of a site are kept, and none ever changes.
        var isKept = table == SettingsTables.OfSites;
        if (!isKept && download.IsComplete)
        {
            var hasSite = columns.Contains("site_id");
            await session.ExecuteAsync(
                $"DELETE FROM {table} WHERE {(hasSite ? OfThisSite : "business_id = @business")}", cancel, hasSite ? site : [site[0]]).ConfigureAwait(false);
        }
        else if (!isKept && rows.Length > 0)
        {
            // All old rows go before a new one comes. Otherwise two items could not swap their codes.
            var keys = await session.QueryAsync(
                "SELECT name FROM pragma_table_info(@table) WHERE pk > 0 ORDER BY pk", r => r.GetString(0), cancel, ("table", table)).ConfigureAwait(false);
            await session.ExecuteAsync(
                $"DELETE FROM {table} WHERE ({string.Join(", ", keys)}) IN (SELECT {string.Join(", ", keys.Select(Read))} FROM json_each(@rows))",
                cancel, ("rows", AsArray(rows))).ConfigureAwait(false);
        }

        var now = rows.Where(r => !r.IsRemoved).ToArray();
        if (now.Length == 0) return;

        // The cloud may be newer and have columns that this program does not know.
        await session.ExecuteAsync(
            $"INSERT INTO {table} ({string.Join(", ", columns)}) SELECT {string.Join(", ", columns.Select(Read))} FROM json_each(@rows) WHERE true ON CONFLICT DO NOTHING",
            cancel, ("rows", AsArray(now))).ConfigureAwait(false);
    }

    private static string Read(string column) => $"json_extract(value, '$.{column}')";

    private static string AsArray(IEnumerable<SettingsRow> rows) => $"[{string.Join(',', rows.Select(r => r.RowJson))}]";
}
