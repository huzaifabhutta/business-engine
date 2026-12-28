using Engine.Core.Amounts;
using Engine.Runtime.Customers;

namespace Engine.Runtime.Storage;

/// <summary>Contacts, and what they owe.</summary>
public interface ICustomerStore
{
    /// <summary>Adds a contact, or replaces the one with the same ID.</summary>
    /// <param name="contact">The contact.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task SaveAsync(Contact contact, CancellationToken cancel);

    /// <summary>Finds a contact.</summary>
    /// <param name="contactId">Their ID.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The contact, or null.</returns>
    Task<Contact?> FindAsync(Guid contactId, CancellationToken cancel);

    /// <summary>Adds a change of what a customer owes.</summary>
    /// <param name="entry">The change.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is added.</returns>
    Task AddAsync(CustomerEntry entry, CancellationToken cancel);

    /// <summary>Adds up all changes.</summary>
    /// <param name="contactId">The customer.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>What they owe. Below zero when they paid too much.</returns>
    Task<Money> BalanceAsync(Guid contactId, CancellationToken cancel);

    /// <summary>Finds out who bought something on credit.</summary>
    /// <param name="documentId">The sale.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The customer, or null when nothing was on credit.</returns>
    Task<Guid?> FindDebtorAsync(Guid documentId, CancellationToken cancel);
}
