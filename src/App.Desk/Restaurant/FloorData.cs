using System.Collections.Frozen;
using App.Desk.Connection;
using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Tables;

namespace App.Desk.Restaurant;

/// <summary>What the restaurant screens show. It is read again when the site says that something changed.</summary>
internal sealed class FloorData
{
    private const string TableKey = "table";
    private readonly SiteInfo _site;
    private readonly TimeProvider _time;
    private readonly Newest<IReadOnlyList<OrderInfo>> _orders;
    private readonly Newest<TablePlan> _tables;
    private readonly Newest<IReadOnlyList<Place>> _places;
    private readonly Newest<IReadOnlyList<SoldOutInfo>> _soldOut;
    private readonly Newest<IReadOnlyList<StaffName>> _names;
    private IReadOnlyList<StaffName> _known = [];
    private IReadOnlyList<SoldOutInfo> _gone = [];
    private readonly Newest<(MenuContent Menu, IReadOnlyList<ItemInfo> Items)> _menu;

    public FloorData(DeskClient client, SiteInfo site, TimeProvider time, CancellationToken cancel)
    {
        (_site, _time) = (site, time);
        _orders = new(() => client.AskAsync(new ListOpenOrders(), cancel), orders => Orders = orders);
        _tables = new(() => client.AskAsync(new ListTables(), cancel), plan => Plan = plan);
        _places = new(() => client.AskAsync(new ListPlaces(), cancel), places => IsKitchenTold = places.Any(p => p.IsActive));
        _soldOut = new(() => client.AskAsync(new ListSoldOut(), cancel), soldOut => _gone = soldOut);
        _names = new(() => client.AskAsync(new ListStaffNames(), cancel), names => _known = names);
        _menu = new(
            async () => (await client.AskAsync(new ReadMenu(), cancel).ConfigureAwait(true), await client.AskAsync(new ListItems(), cancel).ConfigureAwait(true)),
            answer => UseMenu(answer.Menu, answer.Items));
    }

    public IReadOnlyList<StaffInfo> Staff => _site.Staff;

    /// <summary>Every open order.</summary>
    public IReadOnlyList<OrderInfo> Orders { get; private set; } = [];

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
        if (type is null or "restaurant.save-area" or "restaurant.save-table") work.Add(_tables.ReadAsync());
        if (type is null or "item.saved" or "restaurant.save-dish" or "restaurant.save-extra" or "restaurant.save-menu-group") work.Add(_menu.ReadAsync());
        if (type is null or "restaurant.save-place") work.Add(_places.ReadAsync());
        if (type is null or "item.availability") work.Add(_soldOut.ReadAsync());
        if (type is null or "settings.applied") work.Add(_names.ReadAsync());
        await Task.WhenAll(work).ConfigureAwait(true);
    }

    public Task ReadOrdersAsync() => _orders.ReadAsync();

    public OrderInfo? FindOrder(Guid orderId) => Orders.FirstOrDefault(o => o.Content.OrderId == orderId);

    public IReadOnlyList<OrderInfo> OrdersOf(Table table) => [.. Orders.Where(o => TableIdOf(o.Content.Attributes) == table.TableId)];

    /// <summary>Whether it cannot be ordered: all of the dish, or only this size.</summary>
    public bool IsSoldOut(Guid itemId, Guid? sizeId) => _gone.Any(g => g.ItemId == itemId && (g.VariantId is null || g.VariantId == sizeId) && !(g.Until <= _time.GetUtcNow()));

    public Table? TableOf(IReadOnlyDictionary<string, string>? attributes) =>
        TableIdOf(attributes) is { } id ? Plan.Tables.FirstOrDefault(t => t.TableId == id) : null;

    public string? NameOf(IReadOnlyDictionary<string, string>? attributes) =>
        attributes?.GetValueOrDefault("waiter") is { } waiter && Guid.TryParse(waiter, out var id) ? _known.FirstOrDefault(s => s.UserId == id)?.Name : null;

    public int MinutesSince(DateTimeOffset time) => Math.Max(0, (int)(_time.GetUtcNow() - time).TotalMinutes);

    public static Guid? TableIdOf(IReadOnlyDictionary<string, string>? attributes) =>
        attributes?.GetValueOrDefault(TableKey) is { } table && Guid.TryParse(table, out var id) ? id : null;

    public static decimal TotalOf(IEnumerable<SaleLine> lines) => lines.Sum(TotalOf);

    public static decimal TotalOf(SaleLine line) => decimal.Round(line.UnitPrice * line.Quantity, 2, MidpointRounding.AwayFromZero) - line.Discount;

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
