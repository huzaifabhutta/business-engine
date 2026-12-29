using Engine.Contracts.Commands;

namespace Engine.Contracts.Tax;

/// <summary>
/// Puts a rejected or uncertain invoice back in the queue. For an uncertain one, a person must first have looked it up at the authority,
/// because sending it twice makes two tax invoices for one sale.
/// </summary>
/// <param name="DocumentId">The sale or credit note.</param>
public sealed record SendInvoiceAgain(Guid DocumentId) : ICommand<bool>;
