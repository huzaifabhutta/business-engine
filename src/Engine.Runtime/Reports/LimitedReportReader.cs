using Engine.Contracts.Modules;
using Engine.Contracts.Reports;
using Engine.Core.Refusals;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Reports;

/// <summary>Gives a report only the sites that were checked, whatever the report itself asks for.</summary>
/// <param name="records">The finished documents.</param>
/// <param name="allowed">What the person may see.</param>
/// <param name="tables">The tables of the module that the report belongs to.</param>
internal sealed class LimitedReportReader(ISaleRecordStore records, ReportRequest allowed, IModuleTables tables) : IReportReader
{
    public IModuleTables OwnTables => tables;

    public IAsyncEnumerable<SaleRecord> ReadSalesAsync(ReportRequest request, CancellationToken cancel) =>
        request.BusinessId == allowed.BusinessId && request.SiteIds.All(allowed.SiteIds.Contains)
            ? records.ReadSalesAsync(request, cancel)
            : throw new RefusedException("report.sites-exceeded", "The report asked for sites that were not allowed.");
}
