using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Reports;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Answers <see cref="CompareSites"/>. The figures are those of the dashboard of each site.</summary>
public sealed class CompareSitesHandler : QueryHandler<CompareSites, IReadOnlyList<SiteDay>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ViewAllSites;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<SiteDay>> HandleAsync(CompareSites query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var arrivals = (await transaction.Online.ReadArrivalsAsync(cancel).ConfigureAwait(false)).ToDictionary(a => a.SiteId);
        var days = new List<SiteDay>();
        foreach (var site in (await moment.ReadSitesAsync(transaction, cancel).ConfigureAwait(false))
            .OrderBy(s => s.Settings.SiteName, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.SiteId))
        {
            var arrival = arrivals.GetValueOrDefault(site.SiteId) ?? new SiteArrival(site.SiteId, null, false, false, null, null);
            var rule = site.Settings.ToBusinessDay();
            var date = query.Date ?? rule.DateOf(moment.Time);
            var day = await DayReader.ReadAsync(moment.Context.BusinessId, site, date, arrival.UntilWhen(moment.Time) ?? moment.Time, transaction, cancel).ConfigureAwait(false);
            days.Add(new SiteDay(site.SiteId, site.Settings.SiteName, arrival.Judge(date, rule, day.Now.Bills > 0, moment.Time), arrival.LastHeardAt, day));
        }

        return days;
    }
}
