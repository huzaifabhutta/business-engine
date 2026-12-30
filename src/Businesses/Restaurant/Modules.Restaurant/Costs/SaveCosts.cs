using Engine.Contracts.Commands;

namespace Modules.Restaurant.Costs;

/// <summary>Says what the sizes of a dish cost. Sizes that are not named keep their cost.</summary>
/// <param name="ItemId">The dish.</param>
/// <param name="Costs">The costs. Null for one that is not known any more.</param>
public sealed record SaveCosts(Guid ItemId, IReadOnlyList<SizeCost> Costs) : ICommand<Guid>;
