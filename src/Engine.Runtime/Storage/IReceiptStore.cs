using Engine.Contracts.Receipts;

namespace Engine.Runtime.Storage;

/// <summary>Every copy of a receipt that was given out.</summary>
public interface IReceiptStore
{
    /// <summary>Counts the copies of a document.</summary>
    /// <param name="documentId">The sale or credit note.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>0 when there is no receipt yet.</returns>
    Task<int> CountAsync(Guid documentId, CancellationToken cancel);

    /// <summary>Adds a copy.</summary>
    /// <param name="documentId">The sale or credit note.</param>
    /// <param name="copyNumber">1 for the original.</param>
    /// <param name="medium">Paper or digital.</param>
    /// <param name="stamp">Who and when.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is added.</returns>
    Task AddAsync(Guid documentId, int copyNumber, ReceiptMedium medium, EntryStamp stamp, CancellationToken cancel);
}
