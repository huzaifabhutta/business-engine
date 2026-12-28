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
        ?? await CheckTableAsync(order, before, context.Tables, cancel).ConfigureAwait(false)
        ?? await CheckLinesAsync(order, before, context.Tables, cancel).ConfigureAwait(false);

    private static string? CheckCustomer(OrderDraft order) => order.Channel == Channels.Phone && order.Fulfilment.ContactId is null
        ? "Please say who is calling."
        : null;

    /// <summary>Reports show who served the guests, so nobody can write down another name.</summary>
    private static string? CheckWaiter(OrderDraft order, OrderDraft? before, ModuleContext context)
    {
        var waiter = Find(order, OrderAttributes.Waiter);
        var expected = before is null ? $"{context.UserId}" : Find(before, OrderAttributes.Waiter);
        return waiter == expected || (waiter is null && before is null) ? null : "An order keeps the name of the person who opened it.";
    }

    private static async Task<string?> CheckTableAsync(OrderDraft order, OrderDraft? before, IModuleTables tables, CancellationToken cancel)
    {
        var name = Find(order, OrderAttributes.Table);
        if (name is null) return order.Channel == Channels.DineIn ? "Please choose a table." : null;
        if (before is not null && name == Find(before, OrderAttributes.Table)) return null;
        var plan = await TableStore.ReadAsync(tables, cancel).ConfigureAwait(false);
        return Guid.TryParse(name, out var id) && plan.Tables.Any(t => t.TableId == id && t.IsActive) ? null : "This table does not exist any more.";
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
