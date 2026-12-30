namespace Modules.Restaurant.Menu;

/// <summary>Something a guest can add to a dish, such as cheese.</summary>
/// <param name="ExtraId">Its ID.</param>
/// <param name="Name">Its name.</param>
/// <param name="Price">What it adds to the price of the dish, in rupees. Can be zero.</param>
/// <param name="IsActive">False when it is no longer offered.</param>
/// <param name="GroupIds">The parts of the menu where it is offered.</param>
public sealed record Extra(Guid ExtraId, string Name, decimal Price, bool IsActive, IReadOnlyList<Guid> GroupIds);
