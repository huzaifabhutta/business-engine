using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Settlements;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Reports;

/// <summary>Answers <see cref="ListReports"/>.</summary>
public sealed class ListReportsHandler : QueryHandler<ListReports, IReadOnlyList<ReportInfo>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Everyone;

    /// <inheritdoc/>
    protected override Task<IReadOnlyList<ReportInfo>> HandleAsync(
        ListReports query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) => Task.FromResult<IReadOnlyList<ReportInfo>>(
        [
            // Running any report needs this permission too.
            .. StandardReports.All.Concat(moment.IsOnline ? [new UnmatchedMoneyReport(moment, transaction)] : []).Concat(moment.Modules.Reports)
                .Where(r => moment.Allows(EnginePermissions.ViewReports) && moment.Allows(r.RequiredPermission)).Select(r => new ReportInfo(r.Name)),
        ]);
}
