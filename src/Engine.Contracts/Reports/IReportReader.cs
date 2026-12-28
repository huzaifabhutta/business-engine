namespace Engine.Contracts.Reports;

/// <summary>Read-only, and already limited to what the user may see.</summary>
public interface IReportReader
{
    /// <summary>Reads finished sales and credit notes, oldest first.</summary>
    /// <param name="request">The sites and dates.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The records, one at a time.</returns>
    IAsyncEnumerable<SaleRecord> ReadSalesAsync(ReportRequest request, CancellationToken cancel);
}
