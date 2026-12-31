using System.Text.Json;
using Engine.Runtime.Json;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;
using Engine.Storage.Sync;

namespace Engine.Storage.Stores;

internal sealed class SqlSettingsStore(SqlScope scope) : ISettingsStore
{
    public async Task<int> AddAsync(SiteSettings settings, CancellationToken cancel)
    {
        // Counted from what is there, because versions come from the site and from the cloud.
        var version = (await scope.Session.QueryAsync(
            "SELECT COALESCE(MAX(version), 0) + 1 FROM site_settings WHERE business_id = @business AND site_id = @site",
            r => r.GetInt64(0), cancel, ("business", scope.BusinessId), ("site", scope.SiteId)).ConfigureAwait(false)).Single();
        await AddAsync(settings, version, cancel).ConfigureAwait(false);
        return (int)version;
    }

    public Task AddRegisteredAsync(SiteSettings settings, CancellationToken cancel) => AddAsync(settings, SyncFigures.RegisteredVersion, cancel);

    public Task<long> ReplaceAsync(SettingsDownload download, CancellationToken cancel) => SettingsReplacer.ReplaceAsync(scope, download, cancel);

    public async Task<SiteSettings?> FindLatestAsync(CancellationToken cancel)
    {
        var latest = await scope.Session.QueryAsync(
            """
            SELECT settings_json, (SELECT submission_json FROM tax_connections WHERE business_id = @business AND site_id = @site ORDER BY version DESC LIMIT 1)
            FROM site_settings WHERE business_id = @business AND site_id = @site ORDER BY version DESC LIMIT 1
            """,
            r => Read(r.GetString(0), r.GetStringOrNull(1)),
            cancel, ("business", scope.BusinessId), ("site", scope.SiteId)).ConfigureAwait(false);
        return latest.Count == 0 ? null : latest[0];
    }

    public async Task<IReadOnlyList<SettingsOfSite>> ReadAllSitesAsync(CancellationToken cancel) => await scope.Session.QueryAsync(
        """
        SELECT s.site_id, s.settings_json,
          (SELECT c.submission_json FROM tax_connections c WHERE c.business_id = @business AND c.site_id = s.site_id ORDER BY c.version DESC LIMIT 1)
        FROM site_settings s
        JOIN (SELECT site_id, MAX(version) AS version FROM site_settings WHERE business_id = @business GROUP BY site_id) newest
          ON newest.site_id = s.site_id AND newest.version = s.version
        WHERE s.business_id = @business
        """,
        r => new SettingsOfSite(r.GetGuid(0), Read(r.GetString(1), r.GetStringOrNull(2))),
        cancel, ("business", scope.BusinessId)).ConfigureAwait(false);

    /// <summary>What a site entered for its tax authority goes before the settings, because the cloud may manage those for all sites together.</summary>
    private Task<int> AddAsync(SiteSettings settings, long version, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO site_settings (business_id, site_id, version, settings_json, applied_at)
        VALUES (@business, @site, @version, @settings, @at)
        """,
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("version", version),
        ("settings", JsonSerializer.Serialize(settings, EngineJson.Options)), ("at", SqlText.From(scope.Time.GetUtcNow())));

    private static SiteSettings Read(string settings, string? connection)
    {
        var read = JsonSerializer.Deserialize<SiteSettings>(settings, EngineJson.Options)!;
        if (connection is null) return read;
        var submission = JsonSerializer.Deserialize<TaxSubmission>(connection, EngineJson.Options)!;
        return read with { Mode = submission.Mode, Submission = submission.IsEmpty ? null : submission, Prepared = submission.IsEmpty ? submission : null };
    }
}
