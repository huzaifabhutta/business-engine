using Engine.Contracts.Events;
using Engine.Contracts.Modules;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;

namespace Modules.Restaurant.Reports;

/// <summary>
/// Remembers the table and the waiter when an order is paid, or when its invoice is printed. Both can have other names later. Many
/// guests pay before they eat, so their table stays taken while food is made for them or waits to be brought.
/// </summary>
internal sealed class PaidOrderReaction : IEventReaction
{
    public async Task ReactAsync(EventEnvelope engineEvent, ModuleContext context, CancellationToken cancel)
    {
        var order = OrderState.Read(engineEvent.PayloadJson);
        var guests = await Guests.FindAsync(order, context.Tables, cancel).ConfigureAwait(false);
        await TicketStore.CloseAsync(order.OrderId, context.Time, context.Time - TicketStore.ReadyTime, context.Tables, cancel).ConfigureAwait(false);
        var waiter = Guid.TryParse(order.Find(OrderAttributes.Waiter), out var id) ? id : (Guid?)null;
        if (order.SaleId is not null && OrderTables.Of(order.Attributes) is { Count: > 0 } tables)
            await SeatAsync(new PaidTable(order.OrderId, tables, waiter, context.Time), context, cancel).ConfigureAwait(false);
        var remembered = new PaidOrder(order.OrderId, order.SaleId ?? order.InvoiceId!.Value, order.Channel, guests.Table, guests.Customer, waiter);
        await (order.SaleId is null
            ? InvoicedOrderStore.AddAsync(remembered, context, cancel) : PaidOrderStore.AddAsync(remembered, context, cancel)).ConfigureAwait(false);
    }

    /// <summary>Whoever got everything and pays, leaves. That also ends what they paid at this table before.</summary>
    private static async Task SeatAsync(PaidTable paid, ModuleContext context, CancellationToken cancel)
    {
        var waiting = context.Parts.Contains(RestaurantModule.KitchenDisplay)
            ? (await TicketStore.ReadUnservedAsync(context.Time, context.Tables, cancel).ConfigureAwait(false)).Select(t => t.OrderId).ToHashSet() : [];
        if (waiting.Contains(paid.OrderId))
        {
            await PaidTableStore.AddAsync(paid, context.Tables, cancel).ConfigureAwait(false);
            return;
        }

        foreach (var before in await PaidTableStore.ReadAsync(context.Time, context.Tables, cancel).ConfigureAwait(false))
        {
            if (before.TableIds.Intersect(paid.TableIds).Any() && !waiting.Contains(before.OrderId))
                await PaidTableStore.RemoveAsync(before.OrderId, context.Tables, cancel).ConfigureAwait(false);
        }
    }
}
