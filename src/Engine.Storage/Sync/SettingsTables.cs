using Engine.Runtime.Modules;
using Engine.Storage.Sql;

namespace Engine.Storage.Sync;

/// <summary>The tables that hold settings. They are changed either at the site or in the cloud, but never in both.</summary>
internal static class SettingsTables
{
    /// <summary>The settings of each site. Every version is kept.</summary>
    public const string OfSites = "site_settings";

    private static readonly string[] Engine = [OfSites, "items", "item_descriptions"];

    /// <summary>How far the first version of the cloud is above that of the site.</summary>
    private const int Gap = 1_000;

    /// <summary>
    /// Saves the settings of sites once more, as the first version of the cloud. A site may have changed its own again before it hears that
    /// they are managed in the cloud. Those would get the same numbers as new ones of the cloud, and nobody could say which of them counts.
    /// </summary>
    /// <param name="session">The transaction in which the cloud takes them over.</param>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site, or null for all.</param>
    /// <param name="now">The time.</param>
    /// <param name="cancel">Stops the work.</param>
    public static Task TakeOverAsync(SqlSession session, Guid businessId, Guid? siteId, DateTimeOffset now, CancellationToken cancel) => session.ExecuteAsync(
        $"""
        INSERT INTO {OfSites} (business_id, site_id, version, settings_json, applied_at)
        SELECT business_id, site_id, version + {Gap}, settings_json, @now FROM {OfSites} s
        WHERE business_id = @business{(siteId is null ? string.Empty : " AND site_id = @site")}
          AND version = (SELECT MAX(version) FROM {OfSites} WHERE business_id = s.business_id AND site_id = s.site_id)
        """,
        cancel, ("business", businessId), ("site", siteId), ("now", SqlText.From(now)));

    /// <summary>All of them, with those of the modules.</summary>
    public static IReadOnlyList<string> All(IEnumerable<ModuleStructure> modules) => [.. Engine, .. modules.SelectMany(m => m.SettingsTables)];
}
