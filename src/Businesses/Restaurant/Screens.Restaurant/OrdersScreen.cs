using App.Desk.Parts;
using App.Desk.Payments;
using App.Desk.Words;

namespace Screens.Restaurant;

/// <summary>Every open order, with and without a table, and beside them the bill of the chosen one.</summary>
internal sealed class OrdersScreen : DeskScreen
{
    private readonly RestaurantWork _work;
    private readonly OrderList _orders;
    private readonly ListPart _lines;
    private readonly OrderTotals _totals;

    public OrdersScreen(RestaurantWork work)
    {
        _work = work;
        work.IsInOrders = true;
        _lines = new ListPart(work.Desk.Words["desk.order"]);
        _totals = new OrderTotals(work, null, PayAsync);
        _orders = new OrderList(work, hasAll: true);
        _orders.List.Moved = RenderBill;
        RenderBill();
    }

    public override string Title => _work.Desk.Words["orders"];

    public override IReadOnlyList<Part> Parts => [_orders.List, _lines, _totals.List];

    public override IReadOnlyList<DeskAction> Actions =>
    [
        .. _orders.Actions,
        new(_work.Desk.Words["open-order"], DeskKey.Enter, () => _orders.OpenAsync(_orders.List.Chosen!), () => _orders.List.Chosen is not null) { IsMain = true },
    ];

    internal override Task UpdateAsync(string? type)
    {
        _orders.Render();
        RenderBill();
        return Task.CompletedTask;
    }

    /// <summary>The chosen order, or null if none is chosen or it is paid.</summary>
    private OrderChanges? Chosen => _orders.List.Chosen?.Subject as OrderChanges;

    private void RenderBill()
    {
        var (order, title) = (Chosen, _orders.List.Chosen?.Title);
        var lines = order is null ? [] : _work.Drafts.LinesOf(order).Select(l => l.Content).ToArray();
        _lines.Fill((_orders.List.Chosen?.Subject is Guid paid ? PaidLines(paid) : lines.Select(_work.RowOf)).Select(r => r with { Group = title }));
        _totals.Show(order?.OrderId ?? default, lines, order is { IsNew: true } or { HasChanges: true });
        Refresh();
    }

    private IEnumerable<Row> PaidLines(Guid orderId) => _work.Data.TicketsOf(orderId).SelectMany(t => t.Lines).Select(l => new Row(l.Name) { Count = DeskWords.Count(l.Quantity), Detail = l.Note });

    private Task PayAsync(PaymentMode mode)
    {
        if (Chosen is not { } order) return Task.CompletedTask;
        if (_work.Data.FindOrder(order.OrderId) is { } saved && !order.HasChanges) return _work.PayAsync(saved, mode);
        _work.Desk.Say(_work.Desk.Words["save-first"], isBad: true);
        return Task.CompletedTask;
    }
}
