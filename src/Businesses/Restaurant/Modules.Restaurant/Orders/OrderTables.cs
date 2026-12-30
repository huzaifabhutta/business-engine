using Engine.Contracts.Orders;
using Modules.Restaurant.Tables;

namespace Modules.Restaurant.Orders;

/// <summary>The tables of an order, as its attribute holds them. Guests can sit at several tables that stand together.</summary>
public static class OrderTables
{
    /// <summary>Reads the tables of an order.</summary>
    /// <param name="order">The order.</param>
    /// <returns>Their IDs, the leading one first, or nothing for an order without a table.</returns>
    public static IReadOnlyList<Guid> Of(OrderDraft order) => Of(order.Attributes);

    /// <summary>Reads the tables from the attributes of an order.</summary>
    /// <param name="attributes">The attributes.</param>
    /// <returns>Their IDs, the leading one first.</returns>
    public static IReadOnlyList<Guid> Of(IReadOnlyDictionary<string, string>? attributes) => Read(attributes?.GetValueOrDefault(OrderAttributes.Table));

    /// <summary>Reads the attribute itself.</summary>
    /// <param name="attribute">What it holds.</param>
    /// <returns>The IDs in it. Whatever is no ID is left out.</returns>
    public static IReadOnlyList<Guid> Read(string? attribute) =>
        [.. (attribute ?? string.Empty).Split(',').Select(t => Guid.TryParse(t, out var id) ? id : (Guid?)null).OfType<Guid>()];

    /// <summary>Writes the attribute.</summary>
    /// <param name="tables">The IDs, the leading one first.</param>
    /// <returns>What the attribute holds.</returns>
    public static string Write(IEnumerable<Guid> tables) => string.Join(',', tables);

    /// <summary>What everybody calls these tables: on tickets, receipts, screens and reports.</summary>
    /// <param name="ids">The tables of an order.</param>
    /// <param name="plan">All tables, with the names that they have now.</param>
    /// <returns>For example "4 + 5", or null if there is no table.</returns>
    public static string? NamesOf(IReadOnlyList<Guid> ids, TablePlan plan)
    {
        var names = ids.Select(id => plan.Tables.FirstOrDefault(t => t.TableId == id)?.Name).OfType<string>().ToArray();
        return names.Length == 0 ? null : string.Join(" + ", names);
    }
}
