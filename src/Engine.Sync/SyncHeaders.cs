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

    /// <summary>Where a computer that replaces another one gets the records. The question names the table, and the last row that it has.</summary>
    public const string RecordsPath = "/v1/sync/records";

    /// <summary>Where a site asks which version of the program it may get. The question names the kind of its computer.</summary>
    public const string UpdatePath = "/v1/sync/update";

    /// <summary>Where it gets the file of that version. The question names the version too.</summary>
    public const string UpdateFilePath = "/v1/sync/update/file";

    /// <summary>Where a site brings answers to orders from the internet, and hears of new ones.</summary>
    public const string RequestsPath = "/v1/sync/requests";

    /// <summary>Where a site renews the licence of its computer.</summary>
    public const string LicencePath = "/v1/sync/licence";

    /// <summary>Where a site leaves the recovery key of its backups.</summary>
    public const string RecoveryKeyPath = "/v1/sync/recovery-key";

    /// <summary>Where the computer of a branch sends the code of its owner. The only address without a key.</summary>
    public const string ConnectionPath = "/v1/sync/connection";

    /// <summary>The business.</summary>
    public const string BusinessId = "X-Business-Id";

    /// <summary>The site.</summary>
    public const string SiteId = "X-Site-Id";

    /// <summary>The computer.</summary>
    public const string NodeId = "X-Node-Id";

    /// <summary>Proves that it is this site.</summary>
    public const string SiteKey = "X-Site-Key";
}
