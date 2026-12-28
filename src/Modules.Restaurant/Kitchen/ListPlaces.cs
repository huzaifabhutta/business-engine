using Engine.Contracts.Queries;

namespace Modules.Restaurant.Kitchen;

/// <summary>The kitchens and bars of the site, in the order in which they are shown. Those no longer used are included and marked.</summary>
public sealed record ListPlaces : IQuery<IReadOnlyList<Place>>;
