using Engine.Contracts.Events;
using Engine.Contracts.Modules;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Orders;

namespace Modules.Restaurant.Reports;

/// <summary>
/// Remembers the table and the waiter when an order is paid, or when its invoice is printed. Both can have other names later. Guests who get the
/// invoice have eaten, so nothing that is finished waits for them any more.
/// </summary>
internal sealed class PaidOrderReaction : IEventReaction
{
    public async Task ReactAsync(EventEnvelope engineEvent, ModuleContext context, CancellationToken cancel)
    {
        var order = OrderState.Read(engineEvent.PayloadJson);
        var guests = await Guests.FindAsync(order, context.Tables, cancel).ConfigureAwait(false);
        await TicketStore.CloseAsync(order.OrderId, context.Time, context.Tables, cancel).ConfigureAwait(false);
        var waiter = Guid.TryParse(order.Find(OrderAttributes.Waiter), out var id) ? id : (Guid?)null;
        var remembered = new PaidOrder(order.OrderId, order.SaleId ?? order.InvoiceId!.Value, order.Channel, guests.Table, guests.Customer, waiter);
        await (order.SaleId is null
            ? InvoicedOrderStore.AddAsync(remembered, context, cancel) : PaidOrderStore.AddAsync(remembered, context, cancel)).ConfigureAwait(false);
    }
}
