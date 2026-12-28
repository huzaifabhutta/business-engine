using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Reports;

/// <summary>Answers <see cref="RunReport"/>.</summary>
/// <param name="reports">The reports of the engine and its modules.</param>
public sealed class RunReportHandler(IEnumerable<IReport> reports) : QueryHandler<RunReport, ReportTable>
{
    private readonly Dictionary<string, IReport> _reports = reports.ToDictionary(r => r.Name);

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    protected override Task<ReportTable> HandleAsync(
        RunReport query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (!_reports.TryGetValue(query.Name, out var report)) throw new RefusedException("report.unknown", $"There is no report '{query.Name}'.");
        if (query.From > query.To) throw new RefusedException("report.dates-invalid", "The first day is after the last day.");

        moment.Require(report.RequiredPermission);
        if (query.SiteIds.Any(s => s != moment.Context.SiteId)) moment.Require(EnginePermissions.ViewAllSites);

        // The business comes from the checked sender and never from the question.
        var request = new ReportRequest(moment.Context.BusinessId, query.SiteIds, query.From, query.To);
        return report.RunAsync(request, transaction.Reports, cancel);
    }
}
