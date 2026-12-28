using Engine.Contracts.Events;
using Engine.Contracts.Modules;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Orders;

namespace Modules.Restaurant.Reports;

/// <summary>Remembers the table and the waiter when an order is paid. Both can have other names later.</summary>
internal sealed class PaidOrderReaction : IEventReaction
{
    public async Task ReactAsync(EventEnvelope engineEvent, ModuleContext context, CancellationToken cancel)
    {
        var order = OrderState.Read(engineEvent.PayloadJson);
        var guests = await Guests.FindAsync(order, context.Tables, cancel).ConfigureAwait(false);
        var waiter = Guid.TryParse(order.Find(OrderAttributes.Waiter), out var id) ? id : (Guid?)null;
        await PaidOrderStore.AddAsync(
            new PaidOrder(order.OrderId, order.SaleId!.Value, order.Channel, guests.Table, guests.Customer, waiter), context, cancel).ConfigureAwait(false);
    }
}
