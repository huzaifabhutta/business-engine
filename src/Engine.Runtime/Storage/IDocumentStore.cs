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

    /// <summary>Finds out when the site's latest document was made.</summary>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The time, or null if there is no document.</returns>
    Task<DateTimeOffset?> LatestTimeAsync(CancellationToken cancel);
}
