using Engine.Contracts.Modules;
using Engine.Contracts.Orders;
using Modules.Restaurant.Tables;

namespace Modules.Restaurant.Orders;

/// <summary>Checks the tables of an order. Whoever eats in needs one.</summary>
internal sealed class TableCheck : IOrderCheck
{
    public async ValueTask<string?> CheckAsync(OrderDraft order, OrderDraft? before, ModuleContext context, CancellationToken cancel)
    {
        const string gone = "This table no longer exists.";
        var written = order.Attributes?.GetValueOrDefault(OrderAttributes.Table);
        if (written is null) return order.Channel == Channels.DineIn ? "Select a table." : null;
        if (before is not null && written == before.Attributes?.GetValueOrDefault(OrderAttributes.Table)) return null;

        var tables = OrderTables.Of(order);
        if (tables.Distinct().Count() != written.Split(',').Length) return gone;
        IReadOnlyList<Guid> had = before is null ? [] : OrderTables.Of(before);
        var added = tables.Except(had).ToArray();
        var plan = await TableStore.ReadAsync(context.Tables, cancel).ConfigureAwait(false);
        if (added.Any(id => !plan.Tables.Any(t => t.TableId == id && t.IsActive))) return gone;
        if (tables.Count == 1) return null;
        if (await FindOccupiedAsync(order, tables, added, context, cancel).ConfigureAwait(false) is { } occupied) return $"Table {NameOf(occupied)} is occupied. Merge the orders instead.";
        var paid = (await PaidTableStore.ReadAsync(context.Time, context.Tables, cancel).ConfigureAwait(false)).Where(p => !p.TableIds.Contains(tables[0])).SelectMany(p => p.TableIds);
        return added.Intersect(paid).Cast<Guid?>().FirstOrDefault() is { } taken ? $"The guests of table {NameOf(taken)} have paid and are still there. Free the table first." : null;

        string NameOf(Guid id) => plan.Tables.First(t => t.TableId == id).Name;
    }

    /// <summary>
    /// A table can have several bills, but only of the same guests. So a further table must be free, or have a bill of these guests already:
    /// one that is also for a table where they sat before.
    /// </summary>
    private static async Task<Guid?> FindOccupiedAsync(
        OrderDraft order, IReadOnlyList<Guid> tables, IReadOnlyCollection<Guid> added, ModuleContext context, CancellationToken cancel)
    {
        Guid[] theirs = [.. tables.Except(added)];
        if (theirs.Length == 0) theirs = [tables[0]];
        var others = (await context.Orders.ReadAsync(cancel).ConfigureAwait(false))
            .Where(o => o.Content.OrderId != order.OrderId).Select(o => OrderTables.Of(o.Content)).Where(used => !used.Intersect(theirs).Any());
        return added.Except(theirs).Intersect(others.SelectMany(used => used)).Cast<Guid?>().FirstOrDefault();
    }
}
