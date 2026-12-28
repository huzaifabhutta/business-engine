using System.Text.Json;
using Engine.Runtime.Json;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlSettingsStore(SqlScope scope, ICounterStore counters) : ISettingsStore
{
    public async Task<int> AddAsync(SiteSettings settings, CancellationToken cancel)
    {
        var version = await counters.NextAsync("settings", cancel).ConfigureAwait(false);
        await scope.Session.ExecuteAsync(
            """
            INSERT INTO site_settings (business_id, site_id, version, settings_json, applied_at)
            VALUES (@business, @site, @version, @settings, @at)
            """,
            cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("version", version),
            ("settings", JsonSerializer.Serialize(settings, EngineJson.Options)), ("at", SqlText.From(scope.Time.GetUtcNow()))).ConfigureAwait(false);
        return (int)version;
    }

    public async Task<SiteSettings?> FindLatestAsync(CancellationToken cancel)
    {
        var latest = await scope.Session.QueryAsync(
            "SELECT settings_json FROM site_settings WHERE business_id = @business AND site_id = @site ORDER BY version DESC LIMIT 1",
            r => JsonSerializer.Deserialize<SiteSettings>(r.GetString(0), EngineJson.Options)!,
            cancel, ("business", scope.BusinessId), ("site", scope.SiteId)).ConfigureAwait(false);
        return latest.Count == 0 ? null : latest[0];
    }
}
