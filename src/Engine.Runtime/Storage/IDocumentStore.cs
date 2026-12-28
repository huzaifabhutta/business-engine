using Engine.Contracts.Sales;
using Engine.Contracts.Tax;
using Engine.Core.Amounts;
using Engine.Runtime.Documents;

namespace Engine.Runtime.Storage;

/// <summary>Finished sales and credit notes. They can be added and read, never changed.</summary>
public interface IDocumentStore
{
    /// <summary>Adds a finished document. Use <see cref="DocumentRecorder"/>, which also records the event.</summary>
    /// <param name="document">The document.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is added.</returns>
    Task AddAsync(FinishedDocument document, CancellationToken cancel);

    /// <summary>Finds a finished document.</summary>
    /// <param name="documentId">Its ID.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The document exactly as it was added, or null.</returns>
    Task<FinishedDocument?> FindAsync(Guid documentId, CancellationToken cancel);

    /// <summary>Lists the documents of one business day of the site, the newest first.</summary>
    /// <param name="businessDate">The day.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The documents, with what came back of each line.</returns>
    Task<IReadOnlyList<SaleInfo>> ListAsync(DateOnly businessDate, CancellationToken cancel);

    /// <summary>Adds up what was returned of a sale.</summary>
    /// <param name="saleId">The original sale.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The quantity for each line of the sale that something was returned of.</returns>
    Task<IReadOnlyDictionary<Guid, Quantity>> CountReturnedAsync(Guid saleId, CancellationToken cancel);

    /// <summary>Saves what the tax authority said. This is the only thing about a document that can change.</summary>
    /// <param name="documentId">The document.</param>
    /// <param name="result">The latest answer.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task SetTaxResultAsync(Guid documentId, TaxResult result, CancellationToken cancel);

    /// <summary>Reads what the tax authority said.</summary>
    /// <param name="documentId">The document.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The latest answer, or null if there is no such document.</returns>
    Task<TaxResult?> FindTaxResultAsync(Guid documentId, CancellationToken cancel);

    /// <summary>Finds out when the site's latest document was made.</summary>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The time, or null if there is no document.</returns>
    Task<DateTimeOffset?> LatestTimeAsync(CancellationToken cancel);
}
