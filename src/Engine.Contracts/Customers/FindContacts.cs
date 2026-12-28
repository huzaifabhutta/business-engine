using Engine.Contracts.Queries;

namespace Engine.Contracts.Customers;

/// <summary>Finds contacts by parts of their name or phone number. Returns at most 20, because nobody needs the whole list of customers.</summary>
/// <param name="Text">At least 3 letters or digits. Every word must be found.</param>
public sealed record FindContacts(string Text) : IQuery<IReadOnlyList<ContactInfo>>;
