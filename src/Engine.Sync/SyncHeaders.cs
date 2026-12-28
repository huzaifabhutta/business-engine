namespace Engine.Sync;

/// <summary>What each request to the cloud carries besides the records.</summary>
public static class SyncHeaders
{
    /// <summary>Where batches are sent.</summary>
    public const string BatchPath = "/v1/sync/batches";

    /// <summary>Where the figures of a site are sent, once a day.</summary>
    public const string ComparisonPath = "/v1/sync/comparisons";

    /// <summary>Where a site asks for settings. The question says after which version.</summary>
    public const string SettingsPath = "/v1/sync/settings";

    /// <summary>The business.</summary>
    public const string BusinessId = "X-Business-Id";

    /// <summary>The site.</summary>
    public const string SiteId = "X-Site-Id";

    /// <summary>The computer.</summary>
    public const string NodeId = "X-Node-Id";

    /// <summary>Proves that it is this site.</summary>
    public const string SiteKey = "X-Site-Key";
}
