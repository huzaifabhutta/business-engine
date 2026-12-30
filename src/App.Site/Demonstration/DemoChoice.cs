using Engine.Contracts.Sales;

namespace App.Site.Demonstration;

/// <summary>One size of a dish that guests can order.</summary>
/// <param name="Dish">The dish.</param>
/// <param name="Place">The name of the kitchen that makes it.</param>
/// <param name="Order">Makes a new line of an order from a quantity.</param>
internal sealed record DemoChoice(DemoDish Dish, string Place, Func<decimal, SaleLine> Order);
