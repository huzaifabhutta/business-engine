namespace Engine.Contracts.Receipts;

/// <summary>Lets a module add notes to receipts.</summary>
public interface IReceiptNoteSource
{
    /// <summary>Returns the notes for one document, or an empty list.</summary>
    /// <param name="documentId">The sale or credit note.</param>
    /// <param name="cancel">Set when the time limit for modules has passed.</param>
    /// <returns>The notes, in the order they are shown.</returns>
    ValueTask<IReadOnlyList<ReceiptNote>> GetNotesAsync(Guid documentId, CancellationToken cancel);
}
