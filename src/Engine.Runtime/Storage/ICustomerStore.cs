using Engine.Contracts.Customers;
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

    /// <summary>Finds contacts by parts of their name or phone number.</summary>
    /// <param name="text">One or more words. Every word must be found.</param>
    /// <param name="limit">The most to return.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The contacts by name.</returns>
    Task<IReadOnlyList<Contact>> SearchAsync(string text, int limit, CancellationToken cancel);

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

    /// <summary>Lists who still owes something.</summary>
    /// <param name="limit">The most to return.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>Their names.</returns>
    Task<IReadOnlyList<string>> ListDebtorsAsync(int limit, CancellationToken cancel);

    /// <summary>Lists customers by name, with what they bought and owe.</summary>
    /// <param name="query">Which ones.</param>
    /// <param name="limit">The most to return.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The customers.</returns>
    Task<IReadOnlyList<CustomerSummary>> ListAsync(ListCustomers query, int limit, CancellationToken cancel);

    /// <summary>Adds up what one customer bought and owes.</summary>
    /// <param name="contactId">The customer.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The customer, or null if there is none.</returns>
    Task<CustomerSummary?> SummariseAsync(Guid contactId, CancellationToken cancel);

    /// <summary>Adds up what all customers owe. Those who paid too much do not count.</summary>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The sum.</returns>
    Task<Money> TotalOwedAsync(CancellationToken cancel);

    /// <summary>Reads what a customer bought and paid, the newest first.</summary>
    /// <param name="contactId">The customer.</param>
    /// <param name="after">Only what is older, or null for the newest.</param>
    /// <param name="limit">The most to return.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The entries.</returns>
    Task<IReadOnlyList<AccountEntry>> ReadAccountAsync(Guid contactId, AccountPosition? after, int limit, CancellationToken cancel);

    /// <summary>Finds a payment towards a balance.</summary>
    /// <param name="paymentId">Its ID.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The payment, or null.</returns>
    Task<CustomerPayment?> FindPaymentAsync(Guid paymentId, CancellationToken cancel);

    /// <summary>Finds out who bought something on credit.</summary>
    /// <param name="documentId">The sale.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The customer, or null when nothing was on credit.</returns>
    Task<Guid?> FindDebtorAsync(Guid documentId, CancellationToken cancel);
}
