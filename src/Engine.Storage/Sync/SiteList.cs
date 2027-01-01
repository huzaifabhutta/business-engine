using System.Text.Json;
using Engine.Core.Health;
using Engine.Core.Licences;
using Engine.Runtime.Json;
using Engine.Runtime.Settings;
using Engine.Storage.Sql;

namespace Engine.Storage.Sync;

/// <summary>Tells support how all sites are. It shows nothing that a business sold.</summary>
/// <param name="database">The database of the cloud, opened by the user that owns the tables. The program itself cannot list other businesses.</param>
public sealed class SiteList(PostgresDatabase database)
{
    /// <summary>Reads every site, also those that never connected a computer.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The sites. Those that need help come first.</returns>
    public Task<IReadOnlyList<SiteOverview>> ReadAsync(CancellationToken cancel) => ReadAsync(null, cancel);

    /// <summary>Reads the sites of one business.</summary>
    /// <param name="businessId">The business, or null for all.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The sites. Those that need help come first.</returns>
    public async Task<IReadOnlyList<SiteOverview>> ReadAsync(Guid? businessId, CancellationToken cancel)
    {
        var sites = await database.ReadAsync(
            Guid.Empty, Guid.Empty,
            session => session.QueryAsync("SELECT business_id, site_id FROM sync_sites UNION SELECT business_id, site_id FROM site_settings ORDER BY business_id, site_id", r => (Business: r.GetGuid(0), Site: r.GetGuid(1)), cancel),
            cancel).ConfigureAwait(false);
        var all = new List<SiteOverview>();
        foreach (var (business, site) in sites.Where(s => businessId is null || s.Business == businessId))
            all.Add(await database.ReadAsync(business, site, session => ReadAsync(session, business, site, cancel), cancel).ConfigureAwait(false));
        return [.. all.OrderByDescending(s => s.NeedsHelp).ThenBy(s => s.Name, StringComparer.Ordinal)];
    }

    /// <summary>What each site was registered or set up with.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The newest settings of all sites.</returns>
    public async Task<IReadOnlyList<(Guid BusinessId, Guid SiteId, SiteSettings Settings)>> ReadSettingsAsync(CancellationToken cancel) => await database.ReadAsync(
        Guid.Empty, Guid.Empty,
        session => session.QueryAsync(
            "SELECT DISTINCT ON (business_id, site_id) business_id, site_id, settings_json FROM site_settings ORDER BY business_id, site_id, version DESC",
            r => (r.GetGuid(0), r.GetGuid(1), JsonSerializer.Deserialize<SiteSettings>(r.GetString(2), EngineJson.Options)!), cancel),
        cancel).ConfigureAwait(false);

    /// <summary>Whether an owner of a business can sign in online.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>False as long as no owner used an invitation.</returns>
    public Task<bool> HasOwnerJoinedAsync(Guid businessId, CancellationToken cancel) => database.ReadAsync(
        businessId, Guid.Empty,
        async session => (await session.QueryAsync("SELECT 1 FROM online_accounts WHERE business_id = @business LIMIT 1", _ => true, cancel, ("business", businessId)).ConfigureAwait(false)).Count > 0,
        cancel);

    private async Task<SiteOverview> ReadAsync(SqlSession session, Guid businessId, Guid siteId, CancellationToken cancel)
    {
        (string, object?)[] site = [("business", businessId), ("site", siteId)];
        var settings = (await session.QueryAsync(
            "SELECT settings_json FROM site_settings WHERE business_id = @business AND site_id = @site ORDER BY version DESC LIMIT 1",
            r => JsonSerializer.Deserialize<SiteSettings>(r.GetString(0), EngineJson.Options)!, cancel, site).ConfigureAwait(false)).FirstOrDefault();

        // After a replacement there are two computers. The newest one counts.
        var computer = (await session.QueryAsync(
            """
            SELECT program_version, free_bytes, last_backup_at, backup_problem, error_count FROM site_health
            WHERE business_id = @business AND site_id = @site ORDER BY noted_at DESC LIMIT 1
            """,
            r => new ComputerCondition(r.GetString(0), r.IsDBNull(1) ? null : r.GetInt64(1), ReadTime(r.GetStringOrNull(2)), r.GetStringOrNull(3), r.GetInt64(4)),
            cancel, site).ConfigureAwait(false)).FirstOrDefault();
        var (isConnected, hasRecords, lastSync, isComplete, differences) = (await session.QueryAsync(
            "SELECT received_at, is_complete, COALESCE(differences_json, '[]'), last_number > 0 OR replaced_keys IS NOT NULL FROM sync_sites WHERE business_id = @business AND site_id = @site",
            r => (true, r.GetBoolean(3), ReadTime(r.GetStringOrNull(0)), r.GetFlag(1), JsonSerializer.Deserialize<SyncDifference[]>(r.GetString(2))!.Length), cancel, site).ConfigureAwait(false)).FirstOrDefault();
        var (waiting, undecided) = (await session.QueryAsync(
            """
            SELECT COUNT(*) FILTER (WHERE t.status = 'Pending'), COUNT(*) FILTER (WHERE t.status <> 'Pending')
            FROM document_tax t JOIN documents d ON d.document_id = t.document_id
            WHERE t.business_id = @business AND d.site_id = @site AND t.status IN ('Pending', 'Rejected', 'Uncertain')
            """,
            r => (r.GetInt64(0), r.GetInt64(1)), cancel, site).ConfigureAwait(false)).Single();

        // The first settings tell since when the site works, unless its computer was replaced. Before they arrived, nothing can be late.
        var since = (await session.QueryAsync(
            """
            SELECT COALESCE(
              (SELECT n.started_at FROM site_health h JOIN site_nodes n ON n.business_id = h.business_id AND n.site_id = h.site_id AND n.node_id = h.node_id
                WHERE h.business_id = @business AND h.site_id = @site AND n.number_code <> '' ORDER BY h.noted_at DESC LIMIT 1),
              (SELECT MIN(applied_at) FROM site_settings WHERE business_id = @business AND site_id = @site AND version > 0))
            """,
            r => ReadTime(r.GetStringOrNull(0)), cancel, site)
            .ConfigureAwait(false)).Single();
        var warnings = since is null || !isConnected ? [] : new SiteCondition(since.Value, computer, IsConnected: true, lastSync).FindWarnings(database.Time.GetUtcNow());
        var licence = (await session.QueryAsync(
            "SELECT paid_until, is_stopped, issued_at, valid_until FROM issued_licences WHERE business_id = @business AND site_id = @site",
            r => new SiteLicence(
                new LicenceTerms(r.GetStringOrNull(0) is { } paid ? SqlText.ToDate(paid) : null, r.GetFlag(1)), ReadTime(r.GetStringOrNull(2)), ReadTime(r.GetStringOrNull(3))),
            cancel, site).ConfigureAwait(false)).SingleOrDefault();
        return new SiteOverview(businessId, siteId, settings is null ? null : $"{settings.BusinessName}, {settings.SiteName}", computer, lastSync, isComplete, waiting, undecided, differences, warnings, licence)
        {
            Settings = settings,
            IsConnected = isConnected,
            HasRecords = hasRecords,
            HasRecoveryKey = (await session.QueryAsync(
                "SELECT 1 FROM site_recovery_keys WHERE business_id = @business AND site_id = @site LIMIT 1", _ => true, cancel, site).ConfigureAwait(false)).Count > 0,
            CodeEndsAt = await FindOpenCodeAsync(session, site, cancel).ConfigureAwait(false),
        };
    }

    /// <summary>Until when somebody can still connect a computer with the last code, or null if there is none.</summary>
    private async Task<DateTimeOffset?> FindOpenCodeAsync(SqlSession session, (string, object?)[] site, CancellationToken cancel)
    {
        var ends = (await session.QueryAsync(
            "SELECT ends_at FROM connection_codes WHERE business_id = @business AND site_id = @site AND used_key_hash IS NULL", r => ReadTime(r.GetString(0)), cancel, site)
            .ConfigureAwait(false)).FirstOrDefault();
        return ends > database.Time.GetUtcNow() ? ends : null;
    }

    private static DateTimeOffset? ReadTime(string? text) => text is null ? null : SqlText.ToTime(text);
}

/// <summary>What support sees of a site.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The site.</param>
/// <param name="Name">The names of the business and the site, or null if it never sent anything.</param>
/// <param name="Computer">What its program saw of its computer when it last looked.</param>
/// <param name="LastSyncAt">When the cloud last heard from it.</param>
/// <param name="IsComplete">Whether everything of the first copy arrived.</param>
/// <param name="WaitingInvoices">How many documents wait for a number of the tax authority.</param>
/// <param name="UndecidedInvoices">How many a manager has to decide about, because they were refused or got no answer.</param>
/// <param name="Differences">How many differences the last daily comparison found.</param>
/// <param name="Warnings">The codes of what somebody should do something about.</param>
/// <param name="Licence">Its licence, or null if its computer never asked for one.</param>
public sealed record SiteOverview(
    Guid BusinessId, Guid SiteId, string? Name, ComputerCondition? Computer, DateTimeOffset? LastSyncAt, bool IsComplete, long WaitingInvoices, long UndecidedInvoices,
    int Differences, IReadOnlyList<string> Warnings, SiteLicence? Licence)
{
    /// <summary>What it was registered with, or null if it never sent its settings.</summary>
    public SiteSettings? Settings { get; init; }

    /// <summary>Whether a computer is connected.</summary>
    public bool IsConnected { get; init; }

    /// <summary>Whether a computer ever sent real records, so that only a replacement can take its place.</summary>
    public bool HasRecords { get; init; }

    /// <summary>Whether the key that opens its backups is here.</summary>
    public bool HasRecoveryKey { get; init; }

    /// <summary>Until when the last code for its computer works, or null if nobody can use one.</summary>
    public DateTimeOffset? CodeEndsAt { get; init; }

    /// <summary>Whether support should look at it.</summary>
    public bool NeedsHelp => Warnings.Count > 0 || Differences > 0 || UndecidedInvoices > 0 || Computer?.ErrorCount > 0;
}
