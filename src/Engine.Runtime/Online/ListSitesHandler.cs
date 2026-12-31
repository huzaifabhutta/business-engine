using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Answers <see cref="ListSites"/>.</summary>
public sealed class ListSitesHandler : QueryHandler<ListSites, IReadOnlyList<SiteSummary>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ViewAllSites;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<SiteSummary>> HandleAsync(
        ListSites query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var heard = (await transaction.Online.ReadArrivalsAsync(cancel).ConfigureAwait(false)).ToDictionary(a => a.SiteId, a => a.LastHeardAt);
        return
        [
            .. (await moment.ReadSitesAsync(transaction, cancel).ConfigureAwait(false))
                .Select(s => new SiteSummary(s.SiteId, s.Settings.SiteName, s.Settings.SiteCode, heard.GetValueOrDefault(s.SiteId)))
                .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.SiteId),
        ];
    }
}
