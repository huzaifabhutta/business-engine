using Engine.Contracts.Modules;
using Engine.Contracts.Reports;
using Engine.Core.Refusals;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Reports;

/// <summary>Gives a report only the sites that were checked, whatever the report itself asks for.</summary>
/// <param name="records">The records.</param>
/// <param name="allowed">What the person may see.</param>
/// <param name="tables">The tables of the module that the report belongs to.</param>
/// <param name="settings">The time zone of the site, and the names of people who hold cash.</param>
internal sealed class LimitedReportReader(
    IReportStore records, ReportRequest allowed, IModuleTables tables, SiteSettings settings) : IReportReader
{
    public IModuleTables OwnTables => tables;

    public IAsyncEnumerable<SaleRecord> ReadSalesAsync(ReportRequest request, CancellationToken cancel)
    {
        var zone = settings.ToBusinessDay().TimeZone;
        return records.ReadSalesAsync(Check(request), cancel).Select(r => r with { CompletedAt = TimeZoneInfo.ConvertTime(r.CompletedAt, zone) });
    }

    public Task<IReadOnlyList<PaymentRecord>> ReadPaymentsAsync(ReportRequest request, CancellationToken cancel) =>
        records.ReadPaymentsAsync(Check(request), cancel);

    public async Task<IReadOnlyList<ClosingRecord>> ReadClosingsAsync(ReportRequest request, CancellationToken cancel) =>
        [.. (await records.ReadClosingsAsync(Check(request), cancel).ConfigureAwait(false)).Select(WithName)];

    public Task<IReadOnlyList<StockRecord>> ReadStockAsync(ReportRequest request, CancellationToken cancel) =>
        records.ReadStockAsync(Check(request), cancel);

    public Task<IReadOnlyList<ExceptionRecord>> ReadExceptionsAsync(ReportRequest request, CancellationToken cancel) =>
        records.ReadExceptionsAsync(Check(request), cancel);

    private ReportRequest Check(ReportRequest request) =>
        request.BusinessId == allowed.BusinessId && request.SiteIds.All(allowed.SiteIds.Contains)
            ? request
            : throw new RefusedException("report.sites-exceeded", "The report asked for sites that were not allowed.");

    private ClosingRecord WithName(ClosingRecord record) => record.HolderName.Length > 0
        ? record
        : record with { HolderName = settings.Staff.FirstOrDefault(s => s.UserId == record.HolderId)?.Name ?? record.HolderId.ToString() };
}
