using App.Desk.Parts;
using App.Desk.Payments;

namespace Screens.Restaurant;

/// <summary>The orders that have no table, and beside them the bill of the chosen one.</summary>
internal sealed class OthersScreen : DeskScreen
{
    private readonly RestaurantWork _work;
    private readonly OtherOrders _orders;
    private readonly ListPart _lines;
    private readonly OrderTotals _totals;

    public OthersScreen(RestaurantWork work)
    {
        _work = work;
        _lines = new ListPart(work.Desk.Words["desk.order"]);
        _totals = new OrderTotals(work, null, PayAsync);
        _orders = new OtherOrders(work, isWide: true);
        _orders.List.Moved = RenderBill;
        RenderBill();
    }

    public override string Title => _work.Desk.Words["others"];

    public override IReadOnlyList<Part> Parts => [_orders.List, _lines, _totals.List];

    public override IReadOnlyList<DeskAction> Actions =>
    [
        .. _orders.Actions,
        new(_work.Desk.Words["open-order"], DeskKey.Enter, () => _work.OpenOrderAsync(Chosen!), () => Chosen is not null) { IsMain = true },
    ];

    internal override Task UpdateAsync(string? type)
    {
        _orders.Render();
        RenderBill();
        return Task.CompletedTask;
    }

    private OrderChanges? Chosen => (OrderChanges?)_orders.List.Chosen?.Subject;

    private void RenderBill()
    {
        var order = Chosen;
        var lines = order is null ? [] : _work.Drafts.LinesOf(order).Select(l => l.Content).ToArray();
        _lines.Fill(lines.Select(l => _work.RowOf(l) with { Group = _orders.List.Chosen!.Title }));
        _totals.Show(order?.OrderId ?? default, lines, order is { IsNew: true } or { HasChanges: true });
        Refresh();
    }

    private Task PayAsync(PaymentMode mode)
    {
        if (Chosen is not { } order) return Task.CompletedTask;
        if (_work.Data.FindOrder(order.OrderId) is { } saved && !order.HasChanges) return _work.PayAsync(saved, mode);
        _work.Desk.Say(_work.Desk.Words["save-first"], isBad: true);
        return Task.CompletedTask;
    }
}
