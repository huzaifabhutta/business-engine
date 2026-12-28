using Engine.Contracts.Queries;

namespace Engine.Contracts.Items;

/// <summary>Finds items that are still sold. An exact code comes first, so scanning works too. Returns at most 200.</summary>
/// <param name="Text">Parts of the code or name. Every word must be found.</param>
public sealed record FindItems(string Text) : IQuery<IReadOnlyList<ItemInfo>>;
