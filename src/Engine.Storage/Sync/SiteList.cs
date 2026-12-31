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
    /// <summary>Reads every site that may send its records.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The sites. Those that need help come first.</returns>
    public async Task<IReadOnlyList<SiteOverview>> ReadAsync(CancellationToken cancel)
    {
        var sites = await database.ReadAsync(
            Guid.Empty, Guid.Empty,
            session => session.QueryAsync("SELECT business_id, site_id FROM sync_sites ORDER BY business_id, site_id", r => (Business: r.GetGuid(0), Site: r.GetGuid(1)), cancel),
            cancel).ConfigureAwait(false);
        var all = new List<SiteOverview>();
        foreach (var (business, site) in sites)
            all.Add(await database.ReadAsync(business, site, session => ReadAsync(session, business, site, cancel), cancel).ConfigureAwait(false));
        return [.. all.OrderByDescending(s => s.NeedsHelp).ThenBy(s => s.Name, StringComparer.Ordinal)];
    }

    private async Task<SiteOverview> ReadAsync(SqlSession session, Guid businessId, Guid siteId, CancellationToken cancel)
    {
        (string, object?)[] site = [("business", businessId), ("site", siteId)];
        var name = (await session.QueryAsync(
            "SELECT settings_json FROM site_settings WHERE business_id = @business AND site_id = @site ORDER BY version DESC LIMIT 1",
            r => JsonSerializer.Deserialize<SiteSettings>(r.GetString(0), EngineJson.Options)!, cancel, site).ConfigureAwait(false))
            .Select(s => $"{s.BusinessName}, {s.SiteName}").FirstOrDefault();

        // After a replacement there are two computers. The newest one counts.
        var computer = (await session.QueryAsync(
            """
            SELECT program_version, free_bytes, last_backup_at, backup_problem, error_count FROM site_health
            WHERE business_id = @business AND site_id = @site ORDER BY noted_at DESC LIMIT 1
            """,
            r => new ComputerCondition(r.GetString(0), r.IsDBNull(1) ? null : r.GetInt64(1), ReadTime(r.GetStringOrNull(2)), r.GetStringOrNull(3), r.GetInt64(4)),
            cancel, site).ConfigureAwait(false)).FirstOrDefault();
        var (lastSync, isComplete, differences) = (await session.QueryAsync(
            "SELECT received_at, is_complete, COALESCE(differences_json, '[]') FROM sync_sites WHERE business_id = @business AND site_id = @site",
            r => (ReadTime(r.GetStringOrNull(0)), r.GetFlag(1), JsonSerializer.Deserialize<SyncDifference[]>(r.GetString(2))!.Length), cancel, site).ConfigureAwait(false)).Single();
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
        var warnings = since is null ? [] : new SiteCondition(since.Value, computer, IsConnected: true, lastSync).FindWarnings(database.Time.GetUtcNow());
        var licence = (await session.QueryAsync(
            "SELECT paid_until, is_stopped, issued_at, valid_until FROM issued_licences WHERE business_id = @business AND site_id = @site",
            r => new SiteLicence(
                new LicenceTerms(r.GetStringOrNull(0) is { } paid ? SqlText.ToDate(paid) : null, r.GetFlag(1)), ReadTime(r.GetStringOrNull(2)), ReadTime(r.GetStringOrNull(3))),
            cancel, site).ConfigureAwait(false)).SingleOrDefault();
        return new SiteOverview(businessId, siteId, name, computer, lastSync, isComplete, waiting, undecided, differences, warnings, licence);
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
    /// <summary>Whether support should look at it.</summary>
    public bool NeedsHelp => Warnings.Count > 0 || Differences > 0 || UndecidedInvoices > 0 || Computer?.ErrorCount > 0;
}
