using Engine.Contracts.Commands;

namespace Engine.Runtime.Taxes;

/// <summary>
/// Saves what is about to be sent. Only the program itself uses it, just before sending. The result tells whether it may send now:
/// not if the document has an answer, or if an earlier request is still without one.
/// </summary>
/// <param name="DocumentId">The sale or credit note.</param>
/// <param name="Registration">The authority's number of the station.</param>
/// <param name="Request">What is sent, without passwords or keys.</param>
public sealed record StartTaxRequest(Guid DocumentId, string Registration, string Request) : ICommand<bool>;
