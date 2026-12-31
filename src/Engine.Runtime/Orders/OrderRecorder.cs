using Engine.Contracts.Commands;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Closing;
using Engine.Core.Refusals;
using Engine.Runtime.Cash;
using Engine.Runtime.Items;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Orders;

/// <summary>Saves an order with its event, and the advance payments that came with it.</summary>
internal static class OrderRecorder
{
    public static async Task SaveAsync(
        Order order, string eventType, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        await transaction.Orders.SaveAsync(order, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync(eventType, moment, order, cancel).ConfigureAwait(false);
    }

    /// <summary>Finds an order that can still be changed, if nobody else changed it in the meantime.</summary>
    public static async Task<Order> FindOpenAsync(Guid orderId, int version, IEngineTransaction transaction, CancellationToken cancel)
    {
        var order = await FindAsync(orderId, transaction, cancel).ConfigureAwait(false);
        if (!order.IsOpen) throw new RefusedException("order.finished", "This order can no longer be changed.");
        if (order.Version != version) throw new RefusedException("order.changed-meanwhile", "Someone else changed this order. Look at it again.");
        CheckNotInvoiced(order);
        return order;
    }

    /// <summary>What an invoice says must stay true until it is paid or cancelled.</summary>
    public static void CheckNotInvoiced(Order order)
    {
        if (order.Invoice is { } invoice)
            throw new RefusedException("order.invoiced", $"Invoice {invoice.InvoiceNumber} waits for its money. Cancel it first.");
    }

    /// <summary>Finds an order.</summary>
    public static async Task<Order> FindAsync(Guid orderId, IEngineTransaction transaction, CancellationToken cancel) =>
        await transaction.Orders.FindAsync(orderId, cancel).ConfigureAwait(false)
        ?? throw new RefusedException("order.unknown", "This order does not exist.");

    /// <summary>Checks an order's content as far as it can be checked before it is paid.</summary>
    public static async Task CheckAsync(
        OrderDraft content, OrderDraft? before, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        moment.Modules.CheckAttributes(content.Attributes);
        foreach (var line in content.Lines) moment.Modules.CheckAttributes(line.Attributes);
        if (content.Lines.Count == 0) throw new RefusedException("order.empty", "The order has no items.");
        if (content.Lines.Any(l => l.Quantity <= 0)) throw new RefusedException("order.quantity-invalid", "Every quantity must be more than zero.");
        if (content.Advances.Any(p => p.Amount <= 0)) throw new RefusedException("order.advance-invalid", "An advance payment must be more than zero.");
        if (content.Advances.Any(p => p.Method == PaymentMethod.CustomerCredit))
            throw new RefusedException("order.advance-on-credit", "An advance payment cannot be on credit.");
        if (content.Fulfilment.Method == FulfilmentMethod.Delivery && string.IsNullOrWhiteSpace(content.Fulfilment.Address))
            throw new RefusedException("order.address-missing", "A delivery needs an address.");
        await SoldItems.FindAsync(content.Lines, transaction, cancel).ConfigureAwait(false);
        await SoldOutCheck.CheckAsync(content.Lines, before?.Lines ?? [], moment.Time, transaction, cancel).ConfigureAwait(false);
        await moment.Modules.CheckOrderAsync(content, before, moment, transaction, cancel).ConfigureAwait(false);
    }

    /// <summary>Records cash that is held for the customer until the sale, or given back when there is none.</summary>
    public static async Task PostAdvancesAsync(
        Guid orderId, IEnumerable<Payment> advances, CashMovementKind kind, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var received = advances.ToArray();
        if (received.Length > 0) moment.Require(EnginePermissions.Sell);
        foreach (var advance in received.Where(p => p.Method == PaymentMethod.Cash))
        {
            var entry = new CashEntry(moment.Drawer, kind, new Money(advance.Amount), "Advance payment", null, orderId, moment.Stamp);
            await transaction.Cash.AddAsync(entry, cancel).ConfigureAwait(false);
        }
    }

    public static Task AuditAsync(
        CommandContext context, string action, Order order, object details, IEngineTransaction transaction, CancellationToken cancel) =>
        transaction.Audit.AddAsync(context, action, order.Content.OrderId, details, cancel);
}
