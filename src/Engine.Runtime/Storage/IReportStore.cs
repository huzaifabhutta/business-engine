using Engine.Contracts.Reports;

namespace Engine.Runtime.Storage;

/// <summary>Records as reports see them, of every site of the business that this database has.</summary>
public interface IReportStore
{
    /// <summary>Reads finished sales and returns. What goes back to customers is negative.</summary>
    /// <param name="request">Which sites and business days.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The documents by site and day.</returns>
    IAsyncEnumerable<SaleRecord> ReadSalesAsync(ReportRequest request, CancellationToken cancel);

    /// <summary>Adds up the money that was received and given back, on the day when it moved.</summary>
    /// <param name="request">Which sites and business days.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>One record for each site, day, direction and way of paying.</returns>
    Task<IReadOnlyList<PaymentRecord>> ReadPaymentsAsync(ReportRequest request, CancellationToken cancel);

    /// <summary>Reads the cash of each holder. The name is empty for a holder that is no device.</summary>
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

    /// <summary>Adds something that an owner should notice.</summary>
    /// <param name="record">What happened. Its site is the one of the transaction.</param>
    /// <param name="at">When.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is added.</returns>
    Task AddExceptionAsync(ExceptionRecord record, DateTimeOffset at, CancellationToken cancel);
}
