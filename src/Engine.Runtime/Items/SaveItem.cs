using Engine.Contracts.Commands;

namespace Engine.Runtime.Items;

/// <summary>Adds an item, or changes the one with the same ID. Returns that ID.</summary>
/// <param name="Item">The item.</param>
public sealed record SaveItem(Item Item) : ICommand<Guid>;
