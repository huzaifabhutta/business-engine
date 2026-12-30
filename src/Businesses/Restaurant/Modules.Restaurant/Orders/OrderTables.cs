using Engine.Contracts.Orders;

namespace Modules.Restaurant.Orders;

/// <summary>The tables of an order, as its attribute holds them.</summary>
internal static class OrderTables
{
    /// <summary>Reads them. The first one leads.</summary>
    /// <returns>Their IDs, or nothing for an order without a table.</returns>
    public static IReadOnlyList<Guid> Of(OrderDraft order) => Read(order.Attributes?.GetValueOrDefault(OrderAttributes.Table));

    public static IReadOnlyList<Guid> Read(string? attribute) =>
        [.. (attribute ?? string.Empty).Split(',').Select(t => Guid.TryParse(t, out var id) ? id : (Guid?)null).OfType<Guid>()];
}
