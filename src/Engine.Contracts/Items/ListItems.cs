using Engine.Contracts.Queries;

namespace Engine.Contracts.Items;

/// <summary>Every item that is still sold, by name. For screens that show a catalogue instead of searching.</summary>
public sealed record ListItems : IQuery<IReadOnlyList<ItemInfo>>;
