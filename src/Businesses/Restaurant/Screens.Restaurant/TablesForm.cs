using App.Desk.Connection;
using App.Desk.Parts;
using App.Desk.Words;
using Engine.Contracts.Orders;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;

namespace Screens.Restaurant;

/// <summary>
/// Chooses the tables of an order: further ones, another one instead, or ones whose order becomes one with it. Without an order, new
/// guests get several tables.
/// </summary>
internal sealed class TablesForm
{
    private readonly RestaurantWork _work;
    private readonly OrderChanges? _order;
    private readonly DeskForm _form;
    private readonly ListPart _list;
    private readonly HashSet<Guid> _extra = [];
    private readonly Func<Task> _use;
    private IReadOnlyList<Guid> _chosen;
    private IReadOnlyList<Guid> _shown = [];

    /// <param name="work">What the screens share.</param>
    /// <param name="order">The order, or null for guests who have none yet.</param>
    /// <param name="tryAsync">Does something and leaves the order when someone else ended it.</param>
    public TablesForm(RestaurantWork work, OrderChanges? order, Func<Func<Task>, Task> tryAsync)
    {
        (_work, _order) = (work, order);
        _chosen = Own;
        _list = new ListPart(Words["tables"], SwitchAsync) { Shape = ListShape.Tiles, OpensWith = DeskKey.Space };
        _form = new DeskForm(Words[order is null ? "join-tables" : "order-tables"], _list);
        _use = () => tryAsync(UseAsync);
        Render();
        if (_chosen is [var first, ..]) _list.Choose(r => first.Equals(r.Subject));
    }

    public void Open() => _work.Desk.Open(_form);

    private DeskWords Words => _work.Desk.Words;

    private TablePlan Plan => _work.Data.Plan;

    private IReadOnlyList<Guid> Own => _order is null ? [] : OrderTables.Of(_work.Data.FindOrder(_order.OrderId)?.Content.Attributes);

    /// <summary>The orders that would become one with this one. A separate bill of the same guests stays separate.</summary>
    private OrderInfo[] FindOthers() =>
    [
        .. _work.Data.Orders.Where(o => o.Content.OrderId != _order?.OrderId)
            .Where(o => _extra.Contains(o.Content.OrderId) || (OrderTables.Of(o.Content).Intersect(_chosen).Any() && !OrderTables.Of(o.Content).Intersect(Own).Any()))
            .OrderBy(o => o.PlacedAt),
    ];

    private void Render()
    {
        var tables = Plan.Areas.SelectMany(area => Plan.Tables.Where(t => t.AreaId == area.AreaId && (t.IsActive || _work.Data.OrdersOf(t).Count > 0))
            .Select(t => CreateRow(area, t)));
        var withoutTable = _work.Data.Orders.Where(o => _order is not null && o.Content.OrderId != _order.OrderId && OrderTables.Of(o.Content).Count == 0)
            .Select(o => new Row(NameOf(o))
            {
                Group = Words["join-with"],
                Subject = o.Content.OrderId,
                IsOn = _extra.Contains(o.Content.OrderId),
                Value = TotalOf(o),
            });
        _list.Fill([.. tables, .. withoutTable]);

        var others = FindOthers();
        _shown = [.. others.Select(o => o.Content.OrderId)];
        var chosen = Plan.Tables.Where(t => _chosen.Contains(t.TableId)).ToArray();
        var label = chosen.Length switch
        {
            0 => Words["join"],
            1 => Words["use-table", ("name", chosen[0].Name)],
            var count => Words["use-tables", ("count", count)],
        };
        _form.Do = [new(label, DeskKey.Enter, _use, () => IsPossible(others.Length)) { IsMain = true }];
        _form.Say(
        [
            new(string.Empty, Words[_order is null ? "join-tables-hint" : "order-tables-hint"], FactKind.Hint),
            new(Words["seats", ("count", chosen.Sum(t => t.Seats))], OrderTables.NamesOf(_chosen, Plan) ?? "–", FactKind.Large),
            .. others.Select(o => new Fact(string.Empty, Words["merge-warning", ("name", NameOf(o)), ("total", TotalOf(o))], FactKind.Warning)),
        ]);
        _form.Update();
    }

    private Row CreateRow(Area area, Table table)
    {
        var orders = _work.Data.OrdersOf(table);
        return new Row(table.Name)
        {
            Group = area.Name,
            Subject = table.TableId,
            IsOn = _chosen.Contains(table.TableId),
            Detail = orders.Count == 0 ? $"{Words["free"]} · {Words["seats", ("count", table.Seats)]}" : _work.WaiterOf(orders[0]),
            Value = orders.Count == 0 ? null : Words.Rupees(orders.Sum(o => LineTotals.TotalOf(o.Content.Lines))),
        };
    }

    private bool IsPossible(int others)
    {
        if (_order is null) return _chosen.Count > 1;
        return (_chosen.Count > 0 || Own.Count == 0) && (others > 0 || !_chosen.SequenceEqual(Own));
    }

    private Task SwitchAsync(Row row)
    {
        var id = (Guid)row.Subject!;
        if (Plan.Tables.FirstOrDefault(t => t.TableId == id) is { } table) Switch(table);
        else if (!_extra.Remove(id)) _extra.Add(id);
        Render();
        return Task.CompletedTask;
    }

    /// <summary>Guests at several tables come with all of them. In another area, somebody begins again, because tables there cannot stand beside these.</summary>
    private void Switch(Table table)
    {
        Guid[] group = Own.Contains(table.TableId)
            ? [table.TableId]
            : [table.TableId, .. _work.Data.OrdersOf(table).SelectMany(o => OrderTables.Of(o.Content))];
        var isHere = _chosen.Count == 0 || Plan.Tables.FirstOrDefault(t => t.TableId == _chosen[0])?.AreaId == table.AreaId;
        var chosen = _chosen.Contains(table.TableId) ? [.. _chosen.Except(group)] : isHere ? [.. _chosen, .. group] : group;

        // In the order of the plan, so that everybody calls them the same: "4 + 5" and never "5 + 4".
        _chosen = [.. Plan.Tables.Select(t => t.TableId).Where(chosen.Contains)];
    }

    private async Task UseAsync()
    {
        var others = FindOthers();
        if (!others.Select(o => o.Content.OrderId).SequenceEqual(_shown))
        {
            // Somebody ordered at one of these tables since. Nothing is merged that nobody was told about.
            Render();
            return;
        }

        if (others.Any(o => _work.Drafts.Of(o).HasChanges))
        {
            _work.Desk.Say(Words["save-first"], isBad: true);
            return;
        }

        // An order for takeaway goes to the guests at the table, and not the other way round.
        var own = _order is null ? null : _work.Data.FindOrder(_order.OrderId) ?? throw new OrderGoneException();
        var staying = own is not null && Own.Count > 0 ? own : others.FirstOrDefault(o => OrderTables.Of(o.Content).Count > 0) ?? own;
        if (staying is null)
        {
            await _work.OpenOrderAsync(_work.Drafts.Create(Channels.DineIn, new() { [OrderAttributes.Table] = OrderTables.Write(_chosen) })).ConfigureAwait(true);
            return;
        }

        var id = staying.Content.OrderId;
        foreach (var leaving in others.Prepend(own).OfType<OrderInfo>().Select(o => o.Content.OrderId).Where(o => o != id)) await JoinAsync(id, leaving).ConfigureAwait(true);
        var order = _work.Drafts.Of(_work.Data.FindOrder(id) ?? throw new OrderGoneException());
        if (_chosen.Count > 0 && !_chosen.SequenceEqual(OrderTables.Of(_work.Data.FindOrder(id)!.Content))) await SaveTablesAsync(order).ConfigureAwait(true);
        _work.LastTable = Plan.Tables.FirstOrDefault(t => _chosen.Contains(t.TableId)) ?? _work.LastTable;
        _work.Desk.Say(Words["moved", ("name", NameOf(_work.Data.FindOrder(id) ?? staying))]);
        await _work.OpenOrderAsync(order).ConfigureAwait(true);
        if (_order is not null && _order.OrderId != id) _work.Drafts.Drop(_order);
    }

    /// <summary>After a lost connection, doing it again goes on where it stopped.</summary>
    private async Task JoinAsync(Guid stayingId, Guid leavingId)
    {
        if (_work.Data.FindOrder(stayingId) is not { } into) throw new OrderGoneException();
        if (_work.Data.FindOrder(leavingId) is not { } from) return;
        var isOwn = leavingId == _order?.OrderId;
        if (isOwn) _order!.IsLeaving = true;
        try
        {
            await _work.Desk.Client.SendAsync(new JoinOrders(stayingId, into.Version, leavingId, from.Version), _work.Desk.Session).ConfigureAwait(true);
        }
        catch (Exception problem)
        {
            if (isOwn) _order!.IsLeaving = false;
            if (isOwn && problem is NoConnectionException) _order!.Farewell = Words["moved", ("name", NameOf(into))];
            throw;
        }

        await _work.Data.ReadOrdersAsync().ConfigureAwait(true);
        if (!isOwn) _work.Drafts.Drop(_work.Drafts.Of(from));
    }

    private async Task SaveTablesAsync(OrderChanges order)
    {
        order.Attributes[OrderAttributes.Table] = OrderTables.Write(_chosen);
        try
        {
            await _work.Drafts.SaveAsync(order).ConfigureAwait(true);
        }
        catch
        {
            order.Attributes.Remove(OrderAttributes.Table);
            throw;
        }
    }

    private string NameOf(OrderInfo order) => _work.TitleOf(order.Content.Channel, order.Content.Attributes);

    private string TotalOf(OrderInfo order) => Words.Rupees(LineTotals.TotalOf(order.Content.Lines));
}
