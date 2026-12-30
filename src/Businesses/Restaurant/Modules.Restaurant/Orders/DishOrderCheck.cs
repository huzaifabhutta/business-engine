using Engine.Contracts.Modules;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Modules.Restaurant.Tables;

namespace Modules.Restaurant.Orders;

/// <summary>
/// Checks what is new in an order. What the guests ordered before keeps its price and size, even if the menu changed since then.
/// </summary>
internal sealed class DishOrderCheck : IOrderCheck
{
    public async ValueTask<string?> CheckAsync(OrderDraft order, OrderDraft? before, ModuleContext context, CancellationToken cancel) =>
        CheckCustomer(order)
        ?? CheckWaiter(order, before, context)
        ?? await CheckTablesAsync(order, before, context, cancel).ConfigureAwait(false)
        ?? await CheckLinesAsync(order, before, context.Tables, cancel).ConfigureAwait(false);

    private static string? CheckCustomer(OrderDraft order) => order.Channel == Channels.Phone && order.Fulfilment.ContactId is null
        ? "Enter the name of the customer."
        : null;

    /// <summary>Reports show who served the guests, so nobody can write down another name.</summary>
    private static string? CheckWaiter(OrderDraft order, OrderDraft? before, ModuleContext context)
    {
        var waiter = Find(order, OrderAttributes.Waiter);
        var expected = before is null ? $"{context.UserId}" : Find(before, OrderAttributes.Waiter);
        return waiter == expected || (waiter is null && before is null) ? null : "An order keeps the name of the person who opened it.";
    }

    private static async Task<string?> CheckTablesAsync(OrderDraft order, OrderDraft? before, ModuleContext context, CancellationToken cancel)
    {
        const string gone = "This table no longer exists.";
        var written = Find(order, OrderAttributes.Table);
        if (written is null) return order.Channel == Channels.DineIn ? "Select a table." : null;
        if (before is not null && written == Find(before, OrderAttributes.Table)) return null;

        var tables = OrderTables.Of(order);
        if (tables.Distinct().Count() != written.Split(',').Length) return gone;
        IReadOnlyList<Guid> had = before is null ? [] : OrderTables.Of(before);
        var added = tables.Except(had).ToArray();
        var plan = await TableStore.ReadAsync(context.Tables, cancel).ConfigureAwait(false);
        if (added.Any(id => !plan.Tables.Any(t => t.TableId == id && t.IsActive))) return gone;
        return tables.Count > 1 && await FindOccupiedAsync(order, tables, added, context, cancel).ConfigureAwait(false) is { } occupied
            ? $"Table {plan.Tables.First(t => t.TableId == occupied).Name} is occupied. Merge the orders instead."
            : null;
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

    private static async Task<string?> CheckLinesAsync(OrderDraft order, OrderDraft? before, IModuleTables tables, CancellationToken cancel)
    {
        var known = (before?.Lines ?? []).ToDictionary(l => l.LineId);
        foreach (var line in order.Lines)
        {
            if (known.TryGetValue(line.LineId, out var old) && IsNoMoreThan(line, old)) continue;
            if (await LineCheck.CheckAsync(line, tables, cancel).ConfigureAwait(false) is { } reason) return reason;
        }

        return null;
    }

    private static bool IsNoMoreThan(SaleLine line, SaleLine old) =>
        (line.ItemId, line.VariantId, line.UnitPrice) == (old.ItemId, old.VariantId, old.UnitPrice) && line.Quantity <= old.Quantity
        && ExtrasOf(line) == ExtrasOf(old);

    private static string ExtrasOf(SaleLine line) => line.Attributes?.GetValueOrDefault(LineAttributes.Extras) ?? string.Empty;

    private static string? Find(OrderDraft order, string attribute) => order.Attributes?.GetValueOrDefault(attribute);
}
