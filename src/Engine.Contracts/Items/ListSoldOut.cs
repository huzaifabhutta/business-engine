using Engine.Contracts.Queries;

namespace Engine.Contracts.Items;

/// <summary>What the site cannot sell at the moment.</summary>
public sealed record ListSoldOut : IQuery<IReadOnlyList<SoldOutInfo>>;
