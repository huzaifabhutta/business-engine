using Engine.Contracts.Reports;

namespace Engine.Runtime.Storage;

/// <summary>Finished documents as reports see them, of every site of the business that this database has.</summary>
public interface ISaleRecordStore
{
    /// <summary>Reads them one by one. What goes back to customers is negative.</summary>
    /// <param name="request">Which sites and days.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The documents by site and day.</returns>
    IAsyncEnumerable<SaleRecord> ReadSalesAsync(ReportRequest request, CancellationToken cancel);
}
