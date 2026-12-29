using Modules.Restaurant.Menu;

namespace App.Desk.Restaurant;

/// <summary>How someone wants a dish.</summary>
internal sealed record DishChoice(DishSize Size, IReadOnlyList<Extra> Extras, decimal Quantity, string Note);
