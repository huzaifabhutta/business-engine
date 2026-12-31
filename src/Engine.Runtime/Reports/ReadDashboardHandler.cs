using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Reports;

/// <summary>Answers <see cref="ReadDashboard"/>.</summary>
public sealed class ReadDashboardHandler : QueryHandler<ReadDashboard, Dashboard>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    protected override async Task<Dashboard> HandleAsync(ReadDashboard query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var date = query.Date ?? await transaction.Closings.FindFirstOpenDateAsync(cancel).ConfigureAwait(false) ?? moment.BusinessDate;
        var time = moment.Time;
        if (moment.IsOnline)
        {
            // What was sold since then is not here. Comparing it with more hours of the other day would look like a loss.
            var arrivals = await transaction.Online.ReadArrivalsAsync(cancel).ConfigureAwait(false);
            time = arrivals.FirstOrDefault(a => a.SiteId == moment.Context.SiteId)?.UntilWhen(time) ?? time;
        }

        return await DayReader.ReadAsync(moment.Context.BusinessId, new SettingsOfSite(moment.Context.SiteId, moment.Settings), date, time, transaction, cancel).ConfigureAwait(false);
    }
}
