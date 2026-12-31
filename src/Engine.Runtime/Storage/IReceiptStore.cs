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

    /// <summary>Counts the slips of a payment towards a balance.</summary>
    /// <param name="paymentId">The payment.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>0 when there is none yet.</returns>
    Task<int> CountSlipsAsync(Guid paymentId, CancellationToken cancel);

    /// <summary>Adds a slip of a payment towards a balance.</summary>
    /// <param name="paymentId">The payment.</param>
    /// <param name="copyNumber">1 for the original.</param>
    /// <param name="medium">Paper or digital.</param>
    /// <param name="stamp">Who and when.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is added.</returns>
    Task AddSlipAsync(Guid paymentId, int copyNumber, ReceiptMedium medium, EntryStamp stamp, CancellationToken cancel);

    /// <summary>Counts the copies that were taken from the cloud.</summary>
    /// <param name="documentId">The sale or return.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>How many. At a site there are none.</returns>
    Task<int> CountOnlineAsync(Guid documentId, CancellationToken cancel);

    /// <summary>Records a copy that was taken from the cloud.</summary>
    /// <param name="documentId">The sale or return.</param>
    /// <param name="stamp">When, and by whom.</param>
    /// <param name="userName">Their name.</param>
    /// <param name="cancel">Stops saving.</param>
    /// <returns>When it is done.</returns>
    Task AddOnlineAsync(Guid documentId, EntryStamp stamp, string userName, CancellationToken cancel);
}
