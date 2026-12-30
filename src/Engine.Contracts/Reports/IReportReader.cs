using Engine.Contracts.Modules;

namespace Engine.Contracts.Reports;

/// <summary>What a report can read. It answers only for the sites that the person may see.</summary>
public interface IReportReader
{
    /// <summary>The own tables of the module that adds the report. They can only be read.</summary>
    IModuleTables OwnTables { get; }

    /// <summary>Reads finished sales and returns one by one, so that a long period does not fill the memory.</summary>
    /// <param name="request">Which sites and business days.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The records. What goes back to customers is negative.</returns>
    IAsyncEnumerable<SaleRecord> ReadSalesAsync(ReportRequest request, CancellationToken cancel);

    /// <summary>Adds up the money that was received and given back.</summary>
    /// <param name="request">Which sites and business days.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>One record for each site, day, direction and way of paying.</returns>
    Task<IReadOnlyList<PaymentRecord>> ReadPaymentsAsync(ReportRequest request, CancellationToken cancel);

    /// <summary>Reads the cash of each holder, for closed and open days.</summary>
    /// <param name="request">Which sites and business days.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>One record for each holder and day.</returns>
    Task<IReadOnlyList<ClosingRecord>> ReadClosingsAsync(ReportRequest request, CancellationToken cancel);

    /// <summary>Reads the stock at the start of the period and what changed in it.</summary>
    /// <param name="request">Which sites and business days.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The stock by the name of the item.</returns>
    Task<IReadOnlyList<StockRecord>> ReadStockAsync(ReportRequest request, CancellationToken cancel);

    /// <summary>Reads what an owner should notice.</summary>
    /// <param name="request">Which sites and business days.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The exceptions by time.</returns>
    Task<IReadOnlyList<ExceptionRecord>> ReadExceptionsAsync(ReportRequest request, CancellationToken cancel);
}
