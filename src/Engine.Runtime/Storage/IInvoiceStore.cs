using Engine.Contracts.Cash;
using Engine.Contracts.Sales;
using Engine.Core.Amounts;

namespace Engine.Runtime.Storage;

/// <summary>Invoices that were made before their money was there. Documents that this store does not know were paid when they were made.</summary>
public interface IInvoiceStore
{
    /// <summary>Saves how far an invoice is.</summary>
    /// <param name="documentId">The invoice, or the credit note that cancels it.</param>
    /// <param name="state">How far it is.</param>
    /// <param name="due">What is still to be paid.</param>
    /// <param name="at">When.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task SaveAsync(Guid documentId, InvoiceState state, Money due, DateTimeOffset at, CancellationToken cancel);

    /// <summary>Finds out how far an invoice is.</summary>
    /// <param name="documentId">The document.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The state and what is due, or null for a document that was paid when it was made.</returns>
    Task<(InvoiceState State, Money Due)?> FindAsync(Guid documentId, CancellationToken cancel);

    /// <summary>Adds money that was received for an invoice, or given back with its credit note.</summary>
    /// <param name="documentId">The document.</param>
    /// <param name="payments">The money.</param>
    /// <param name="stamp">Who and when.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is added.</returns>
    Task AddPaymentsAsync(Guid documentId, IReadOnlyList<Payment> payments, EntryStamp stamp, CancellationToken cancel);

    /// <summary>Reads the money that was received for an invoice.</summary>
    /// <param name="documentId">The invoice.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The payments, the first one first.</returns>
    Task<IReadOnlyList<Payment>> ReadPaymentsAsync(Guid documentId, CancellationToken cancel);

    /// <summary>Tells whether a person received money for an invoice.</summary>
    /// <param name="documentId">The invoice.</param>
    /// <param name="userId">The person.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>True if at least one payment was received by them.</returns>
    Task<bool> WasPaidToAsync(Guid documentId, Guid userId, CancellationToken cancel);

    /// <summary>Lists every invoice of the site that nobody has paid.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The invoices without notes, the oldest first.</returns>
    Task<IReadOnlyList<DueInvoice>> ReadDueAsync(CancellationToken cancel);
}
