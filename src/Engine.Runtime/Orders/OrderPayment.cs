using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Core.Refusals;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Orders;

/// <summary>Turns an order into a sale.</summary>
internal static class OrderPayment
{
    /// <summary>Checks that a sale is this order, completely and unchanged.</summary>
    public static async Task<Order> CheckAsync(SaleDraft sale, Guid orderId, IEngineTransaction transaction, CancellationToken cancel)
    {
        var order = await OrderRecorder.FindAsync(orderId, transaction, cancel).ConfigureAwait(false);

        // A delivered order can be paid while someone is on the way with it.
        if (order.SaleId is not null || !(order.IsOpen || order.Status == FulfilmentStatus.HandedOver))
            throw new RefusedException("order.finished", "This order is already paid or cancelled.");
        OrderRecorder.CheckNotInvoiced(order);
        if (!order.HasLines(sale.Lines))
            throw new RefusedException("order.lines-differ", "The sale is not the same as the order. Change the order first.");

        _ = NewPayments(sale.Payments, order);
        return order;
    }

    /// <summary>The payments that come in now. Advances are in the cash records already.</summary>
    public static List<Payment> NewPayments(IReadOnlyList<Payment> all, Order order)
    {
        var payments = all.ToList();
        if (!order.Content.Advances.All(payments.Remove))
            throw new RefusedException("order.advance-missing", "The payments must include the advance payments of the order.");
        return payments;
    }

    /// <summary>Marks the order as paid.</summary>
    public static Task FinishAsync(Order order, Guid saleId, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var status = order.Content.Fulfilment.Method == FulfilmentMethod.Immediate ? FulfilmentStatus.Completed : order.Status;
        var paid = order with { SaleId = saleId, Invoice = null, Status = status, Version = order.Version + 1 };
        return OrderRecorder.SaveAsync(paid, "order.paid", moment, transaction, cancel);
    }
}
