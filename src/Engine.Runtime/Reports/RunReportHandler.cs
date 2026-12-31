using Engine.Contracts.Modules;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Modules;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Settlements;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Reports;

/// <summary>Answers <see cref="RunReport"/>.</summary>
public sealed class RunReportHandler : QueryHandler<RunReport, ReportTable>
{
    private static readonly Dictionary<string, IReport> Reports = StandardReports.All.ToDictionary(r => r.Name);

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    protected override async Task<ReportTable> HandleAsync(
        RunReport query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var (report, tables) = Find(query.Name, moment, transaction);
        if (query.From > query.To) throw new RefusedException("report.dates-invalid", "The first day is after the last day.");

        moment.Require(report.RequiredPermission);
        if (query.SiteIds.Any(s => s != moment.Context.SiteId))
        {
            moment.Require(EnginePermissions.ViewAllSites);

            // An empty report would look like a day without sales. The site of another owner is as unknown as one that does not exist.
            var known = (await moment.ReadSitesAsync(transaction, cancel).ConfigureAwait(false)).Select(s => s.SiteId).ToHashSet();
            if (!known.IsSupersetOf(query.SiteIds)) throw new RefusedException("report.site-unknown", "This business has no such site.");
        }

        // The business comes from the checked sender and never from the question.
        var request = new ReportRequest(moment.Context.BusinessId, query.SiteIds, query.From, query.To);
        return await report.RunAsync(request, new LimitedReportReader(transaction.Reports, request, tables, moment.Settings), cancel).ConfigureAwait(false);
    }

    private static (IReport Report, IModuleTables Tables) Find(string name, SiteMoment moment, IEngineTransaction transaction)
    {
        if (Reports.TryGetValue(name, out var report)) return (report, new NoTables());
        if (moment.IsOnline && name == UnmatchedMoneyReport.ReportName) return (new UnmatchedMoneyReport(moment, transaction), new NoTables());
        return moment.Modules.FindReport(name) is { } added
            ? (added.Report, transaction.OpenTables(added.Structure))
            : throw new RefusedException("report.unknown", $"There is no report '{name}'.");
    }
}
