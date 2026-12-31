using System.Collections.Frozen;
using App.Desk.Connection;
using App.Desk.Parts;
using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Modules.Restaurant;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;

namespace Screens.Restaurant;

/// <summary>What the restaurant screens show. It is read again when the site says that something changed.</summary>
internal sealed class FloorData
{
    private readonly SiteInfo _site;
    private readonly TimeProvider _time;
    private readonly Newest<IReadOnlyList<OrderInfo>> _orders;
    private readonly Newest<TablePlan> _tables;
    private readonly Newest<IReadOnlyList<PaidTable>> _paid;
    private readonly Newest<IReadOnlyList<Place>> _places;
    private readonly Newest<IReadOnlyList<SoldOutInfo>> _soldOut;
    private readonly Newest<IReadOnlyList<StaffName>> _names;
    private readonly Newest<IReadOnlyList<KitchenTicket>> _tickets;
    private IReadOnlyList<KitchenTicket> _cooking = [];
    private IReadOnlyList<StaffName> _known = [];
    private IReadOnlyList<SoldOutInfo> _gone = [];
    private readonly Newest<(MenuContent Menu, IReadOnlyList<ItemInfo> Items)> _menu;

    public FloorData(DeskClient client, SiteInfo site, TimeProvider time, CancellationToken cancel)
    {
        (_site, _time) = (site, time);
        _orders = new(() => client.AskAsync(new ListOpenOrders(), cancel), orders => Orders = orders);
        _tables = new(() => client.AskAsync(new ListTables(), cancel), plan => Plan = plan);
        _paid = new(() => client.AskAsync(new ListPaidTables(), cancel), paid => Paid = paid);
        _places = new(() => client.AskAsync(new ListPlaces(), cancel), UsePlaces);
        _tickets = new(
            async () => IsOn(RestaurantModule.KitchenDisplay) ? await client.AskAsync(new ListUnservedTickets(), cancel).ConfigureAwait(true) : [],
            tickets => _cooking = tickets);
        _soldOut = new(() => client.AskAsync(new ListSoldOut(), cancel), soldOut => _gone = soldOut);
        _names = new(() => client.AskAsync(new ListStaffNames(), cancel), names => _known = names);
        _menu = new(
            async () => (await client.AskAsync(new ReadMenu(), cancel).ConfigureAwait(true), await client.AskAsync(new ListItems(), cancel).ConfigureAwait(true)),
            answer => UseMenu(answer.Menu, answer.Items));
    }

    public IReadOnlyList<StaffInfo> Staff => _site.Staff;

    /// <summary>Every open order.</summary>
    public IReadOnlyList<OrderInfo> Orders { get; private set; } = [];

    /// <summary>Guests who paid before all their food came. Their orders are closed, but they sit there or wait for it.</summary>
    public IReadOnlyList<PaidTable> Paid { get; private set; } = [];

    public TablePlan Plan { get; private set; } = new([], []);

    /// <summary>The parts of the menu that have something to order.</summary>
    public IReadOnlyList<MenuGroup> Groups { get; private set; } = [];

    /// <summary>What can be ordered.</summary>
    public IReadOnlyList<MenuDish> Dishes { get; private set; } = [];

    public IReadOnlyList<Extra> Extras { get; private set; } = [];

    /// <summary>Once there is a kitchen or a bar, saving an order also tells them.</summary>
    public bool IsKitchenTold { get; private set; }

    /// <param name="type">What happened, or null for anything.</param>
    public async Task RefreshAsync(string? type)
    {
        var work = new List<Task>();
        if (type is null || type.StartsWith("order.", StringComparison.Ordinal)) work.Add(ReadOrdersAsync());
        if (type is null or "restaurant.free-table" || type.StartsWith("order.", StringComparison.Ordinal)) work.Add(_paid.ReadAsync());
        if ((type is null or "restaurant.save-area" or "restaurant.save-table" or "restaurant.arrange-area") && IsOn(RestaurantModule.TableService)) work.Add(_tables.ReadAsync());
        if (type is null or "item.saved" or "restaurant.import-menu" or "restaurant.save-dish" or "restaurant.save-extra" or "restaurant.save-menu-group") work.Add(_menu.ReadAsync());
        if (type is null or "restaurant.save-place") work.Add(ReadKitchenAsync());
        else if (type.StartsWith("order.", StringComparison.Ordinal) || type is "restaurant.finish-kitchen-ticket" or "restaurant.serve-tickets") work.Add(_tickets.ReadAsync());
        if (type is null or "item.availability") work.Add(_soldOut.ReadAsync());
        if (type is null or "settings.applied") work.Add(_names.ReadAsync());
        await Task.WhenAll(work).ConfigureAwait(true);
    }

    public Task ReadOrdersAsync() => _orders.ReadAsync();

    public OrderInfo? FindOrder(Guid orderId) => Orders.FirstOrDefault(o => o.Content.OrderId == orderId);

    public IReadOnlyList<OrderInfo> OrdersOf(Table table) => [.. Orders.Where(o => OrderTables.Of(o.Content).Contains(table.TableId))];

    /// <summary>Orders that are paid while the kitchen still makes something for them, or while it waits to be brought.</summary>
    public IReadOnlyList<PaidTable> PaidAndCooking => [.. Paid.Where(p => CookingOf([], [p]) != RowTone.None)];

    /// <summary>What the kitchen makes for an order, as far as nobody marked it as served.</summary>
    public IReadOnlyList<KitchenTicket> TicketsOf(Guid orderId) => [.. _cooking.Where(t => t.OrderId == orderId)];

    public IReadOnlyList<PaidTable> PaidAt(Table table) => [.. Paid.Where(p => p.TableIds.Contains(table.TableId))];

    /// <summary>What a table with these orders needs. Food that waits comes before guests who wait to pay.</summary>
    public RowTone StateOf(IReadOnlyList<OrderInfo> orders, params IReadOnlyList<PaidTable> paid) => CookingOf(orders, paid) switch
    {
        RowTone.Late => RowTone.Late,
        RowTone.Ready => RowTone.Ready,
        _ => orders.Any(o => o.Invoice is not null) ? RowTone.Due : orders.Count > 0 ? RowTone.Busy : paid.Count > 0 ? RowTone.Paid : RowTone.None,
    };

    /// <summary>How far the kitchen is with all of them.</summary>
    public RowTone CookingOf(IReadOnlyList<OrderInfo> orders, IReadOnlyList<PaidTable> paid) =>
        Cooking.StateOf(_cooking, [.. orders.Select(o => o.Content.OrderId), .. paid.Select(p => p.OrderId)], _time.GetUtcNow());

    /// <summary>Whether it cannot be ordered: all of the dish, or only this size.</summary>
    public bool IsSoldOut(Guid itemId, Guid? sizeId) => _gone.Any(g => g.ItemId == itemId && (g.VariantId is null || g.VariantId == sizeId) && !(g.Until <= _time.GetUtcNow()));

    public string? NameOf(IReadOnlyDictionary<string, string>? attributes) =>
        attributes?.GetValueOrDefault("waiter") is { } waiter && Guid.TryParse(waiter, out var id) ? NameOf(id) : null;

    public string? NameOf(Guid? userId) => _known.FirstOrDefault(s => s.UserId == userId)?.Name;

    public int MinutesSince(DateTimeOffset time) => Math.Max(0, (int)(_time.GetUtcNow() - time).TotalMinutes);

    /// <summary>The table that leads, or null if the order has none.</summary>
    public static Guid? TableIdOf(IReadOnlyDictionary<string, string>? attributes) => OrderTables.Of(attributes) is [var id, ..] ? id : null;

    private Task ReadKitchenAsync() => Task.WhenAll(_places.ReadAsync(), _tickets.ReadAsync());

    private void UsePlaces(IReadOnlyList<Place> places) => IsKitchenTold = places.Any(p => p.IsActive);

    private bool IsOn(string part) => _site.Parts.Contains(part);

    private void UseMenu(MenuContent menu, IReadOnlyList<ItemInfo> items)
    {
        var known = items.ToFrozenDictionary(i => i.ItemId);
        var active = menu.Groups.Where(g => g.IsActive).Select(g => g.GroupId).ToHashSet();
        Extras = [.. menu.Extras.Where(e => e.IsActive)];
        Dishes =
        [
            .. menu.Dishes.Where(d => d.IsActive && active.Contains(d.GroupId) && known.ContainsKey(d.ItemId)).Select(d => new MenuDish(d, known[d.ItemId]))
                .OrderBy(d => d.Dish.Position).ThenBy(d => d.Name, StringComparer.CurrentCulture),
        ];
        Groups = [.. menu.Groups.Where(g => active.Contains(g.GroupId) && Dishes.Any(d => d.GroupId == g.GroupId))];
    }
}
