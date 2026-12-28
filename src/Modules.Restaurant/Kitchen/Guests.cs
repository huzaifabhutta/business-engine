using Engine.Contracts.Modules;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;

namespace Modules.Restaurant.Kitchen;

/// <summary>Who the food is for.</summary>
/// <param name="Channel">One of <see cref="Channels"/>.</param>
/// <param name="Table">The name of the table, if they sit at one.</param>
/// <param name="Customer">What to call, if they gave a name.</param>
public sealed record Guests(string Channel, string? Table, string? Customer)
{
    /// <summary>Finds out who an order is for.</summary>
    /// <param name="order">The order.</param>
    /// <param name="tables">The module's own tables.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The guests, with the name that the table has now.</returns>
    internal static async Task<Guests> FindAsync(OrderState order, IModuleTables tables, CancellationToken cancel)
    {
        var plan = await TableStore.ReadAsync(tables, cancel).ConfigureAwait(false);
        var table = Guid.TryParse(order.Find(OrderAttributes.Table), out var id) ? plan.Tables.FirstOrDefault(t => t.TableId == id) : null;
        return new Guests(order.Channel, table?.Name, order.Find(OrderAttributes.Customer));
    }

    /// <summary>For paper, where nobody can choose a language.</summary>
    /// <returns>The shortest text that is clear.</returns>
    public override string ToString() => Table is not null ? $"Table {Table}" : Customer is null ? Channel : $"{Channel}: {Customer}";
}
