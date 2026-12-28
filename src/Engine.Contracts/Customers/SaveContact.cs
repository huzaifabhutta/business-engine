using Engine.Contracts.Commands;

namespace Engine.Contracts.Customers;

/// <summary>Adds a contact, or changes the one with the same ID. Returns that ID.</summary>
/// <param name="ContactId">The contact.</param>
/// <param name="Name">Their name.</param>
/// <param name="Phone">Their phone number, if known.</param>
public sealed record SaveContact(Guid ContactId, string Name, string? Phone) : ICommand<Guid>;
