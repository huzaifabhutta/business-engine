using Engine.Contracts.Queries;

namespace Modules.Restaurant.Kitchen;

/// <summary>The names of the kitchens and bars that print their tickets. Whoever connects a printer needs them, and nothing else about the kitchen.</summary>
public sealed record ListPrintPlaces : IQuery<IReadOnlyList<string>>;
