using Modules.Restaurant.Menu;

namespace Screens.Restaurant;

/// <summary>How someone wants a dish.</summary>
internal sealed record DishChoice(DishSize Size, IReadOnlyList<Extra> Extras, decimal Quantity, string Note);
