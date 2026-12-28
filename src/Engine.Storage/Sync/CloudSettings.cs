using Engine.Runtime.Modules;
using Engine.Runtime.Settings;
using Engine.Storage.Sql;

namespace Engine.Storage.Sync;

/// <summary>Settings that are managed in the cloud, for all sites of a business.</summary>
/// <param name="database">The database of the cloud.</param>
/// <param name="modules">The own tables of the modules.</param>
public sealed class CloudSettings(PostgresDatabase database, IReadOnlyList<ModuleStructure> modules)
{
    /// <summary>Moves the settings of a business to the cloud, as they are there now. From then on its sites cannot change them.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="cancel">Stops the work, and leaves everything as it was.</param>
    /// <returns>True if they were managed at the site before.</returns>
    public Task<bool> ManageAsync(Guid businessId, CancellationToken cancel) => database.WriteAsync(
        businessId, businessId,
        async session =>
        {
            // Waits for sites that are sending right now.
            await session.QueryAsync("SELECT pg_advisory_xact_lock(hashtextextended(@key, 1))", _ => 0, cancel, ("key", $"{businessId}")).ConfigureAwait(false);
            var added = await session.ExecuteAsync(
                "INSERT INTO settings_versions (business_id, version) VALUES (@business, 1) ON CONFLICT DO NOTHING", cancel, ("business", businessId))
                .ConfigureAwait(false);
            if (added == 0) return false;
            foreach (var table in (await CloudTable.ReadAsync(session, SettingsTables.All(modules), cancel).ConfigureAwait(false)).Values)
                await session.QueryAsync(SettingsNotes.NoteAll(table), r => r.GetInt64(0), cancel, ("business", businessId)).ConfigureAwait(false);
            await SettingsTables.TakeOverAsync(session, businessId, null, database.Time.GetUtcNow(), cancel).ConfigureAwait(false);
            return true;
        },
        cancel);

    /// <summary>Reads what a site does not have yet: its own settings, and those of the whole business.</summary>
    /// <param name="sender">The site.</param>
    /// <param name="after">The version that it has. For 0, it gets everything.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The settings, or null if the business does not manage them in the cloud.</returns>
    /// <exception cref="Engine.Core.Refusals.RefusedException">The site is unknown.</exception>
    public Task<SettingsDownload?> ReadAsync(SyncIdentity sender, long after, CancellationToken cancel) => database.ReadAsync<SettingsDownload?>(
        sender.BusinessId, sender.SiteId,
        async session =>
        {
            await CloudInbox.ReadSenderAsync(session, sender, cancel).ConfigureAwait(false);
            if (await FindVersionAsync(session, sender.BusinessId, cancel).ConfigureAwait(false) is not { } version) return null;

            // A site can only be ahead if the cloud lost something. Then nobody knows what, so the site gets everything.
            var isComplete = after == 0 || after > version;
            var rows = await session.QueryAsync(
                """
                SELECT table_name, is_removed, row_json FROM settings_changes
                WHERE business_id = @business AND version > @after AND (site_id IS NULL OR site_id = @site) AND (@complete = 0 OR is_removed = 0)
                ORDER BY version
                """,
                r => new SettingsRow(r.GetString(0), r.GetInt64(1) == 1, r.GetString(2)), cancel,
                ("business", sender.BusinessId), ("site", sender.SiteId), ("after", isComplete ? 0 : after), ("complete", isComplete ? 1L : 0L))
                .ConfigureAwait(false);
            return new SettingsDownload(version, isComplete, rows);
        },
        cancel);

    /// <summary>The newest version of a business, or null if it manages its settings at the site.</summary>
    internal static async Task<long?> FindVersionAsync(SqlSession session, Guid businessId, CancellationToken cancel)
    {
        var found = await session.QueryAsync(
            "SELECT version FROM settings_versions WHERE business_id = @business", r => r.GetInt64(0), cancel, ("business", businessId)).ConfigureAwait(false);
        return found.Count == 0 ? null : found[0];
    }
}
