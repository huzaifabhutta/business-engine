using System.Globalization;
using Engine.Contracts.Modules;
using Modules.Restaurant.Orders;

namespace Modules.Restaurant.Tables;

/// <summary>The tables with an open order, by the names on the plan.</summary>
internal sealed class OccupiedTables : IOpenWork
{
    private static readonly StringComparer ByNumber = StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.NumericOrdering);

    public async Task<IReadOnlyList<string>> FindAsync(ModuleContext context, CancellationToken cancel)
    {
        var orders = (await context.Orders.ReadAsync(cancel).ConfigureAwait(false)).Where(o => OrderTables.Of(o.Content).Count > 0).ToArray();
        if (orders.Length == 0) return [];
        var plan = await TableStore.ReadAsync(context.Tables, cancel).ConfigureAwait(false);
        return [.. orders.Select(o => OrderTables.NamesOf(OrderTables.Of(o.Content), plan) ?? o.Content.Channel).Distinct().Order(ByNumber)];
    }
}
