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
        ListSites query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        [
            .. (await transaction.Settings.ReadAllSitesAsync(cancel).ConfigureAwait(false))
                .Select(s => new SiteSummary(s.SiteId, s.Settings.SiteName, s.Settings.SiteCode, s.Settings.IsOwner(moment.Operator.UserId)))
                .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.SiteId),
        ];
}
