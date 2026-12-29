using Engine.Contracts.Commands;

namespace Engine.Runtime.Items.Presentation;

/// <summary>Says something about an item for customers, instead of what was said before.</summary>
/// <param name="ItemId">The item.</param>
/// <param name="Text">A few words, or null for none.</param>
public sealed record DescribeItem(Guid ItemId, string? Text) : ICommand<ItemDescription>;
