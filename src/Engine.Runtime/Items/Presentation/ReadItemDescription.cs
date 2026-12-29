using Engine.Contracts.Queries;

namespace Engine.Runtime.Items.Presentation;

/// <summary>Reads what customers see of an item.</summary>
/// <param name="ItemId">The item.</param>
public sealed record ReadItemDescription(Guid ItemId) : IQuery<ItemDescription>;
