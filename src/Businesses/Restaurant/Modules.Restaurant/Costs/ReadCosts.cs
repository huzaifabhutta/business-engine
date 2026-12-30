using Engine.Contracts.Queries;

namespace Modules.Restaurant.Costs;

/// <summary>Everything that is known about costs. Only for owners, so it is no part of the menu that every tablet reads.</summary>
public sealed record ReadCosts : IQuery<IReadOnlyList<SizeCost>>;
