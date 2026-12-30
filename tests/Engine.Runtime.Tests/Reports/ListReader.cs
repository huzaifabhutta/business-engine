using System.Runtime.CompilerServices;
using Engine.Contracts.Modules;
using Engine.Contracts.Reports;
using Engine.Runtime.Documents;

namespace Engine.Runtime.Tests.Reports;

/// <summary>Reads finished documents from a list instead of a database.</summary>
internal sealed class ListReader(IReadOnlyList<FinishedDocument> documents) : IReportReader
{
    public IModuleTables OwnTables => throw new NotSupportedException();

    public async Task<IReadOnlyList<PaymentRecord>> ReadPaymentsAsync(ReportRequest request, CancellationToken cancel) =>
    [
        .. (await ReadSalesAsync(request, cancel).ToListAsync(cancel)).SelectMany(s => s.Payments.Select(p =>
            new PaymentRecord(s.SiteId, s.BusinessDate, s.Kind, p.Method, p.Amount))),
    ];

    public Task<IReadOnlyList<ClosingRecord>> ReadClosingsAsync(ReportRequest request, CancellationToken cancel) => throw new NotSupportedException();

    public Task<IReadOnlyList<StockRecord>> ReadStockAsync(ReportRequest request, CancellationToken cancel) => throw new NotSupportedException();

    public Task<IReadOnlyList<ExceptionRecord>> ReadExceptionsAsync(ReportRequest request, CancellationToken cancel) => throw new NotSupportedException();

    public async IAsyncEnumerable<SaleRecord> ReadSalesAsync(
        ReportRequest request, [EnumeratorCancellation] CancellationToken cancel)
    {
        await Task.CompletedTask;
        foreach (var document in documents)
        {
            cancel.ThrowIfCancellationRequested();
            if (request.SiteIds.Contains(document.SiteId) && document.BusinessDate >= request.From && document.BusinessDate <= request.To)
                yield return document.ToSaleRecord();
        }
    }
}
