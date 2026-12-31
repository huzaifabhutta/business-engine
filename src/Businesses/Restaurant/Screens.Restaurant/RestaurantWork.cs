using App.Desk;
using App.Desk.Parts;
using App.Desk.Payments;
using App.Desk.Words;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Modules.Restaurant;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;

namespace Screens.Restaurant;

/// <summary>What the screens of a restaurant share while one person works.</summary>
internal sealed class RestaurantWork : IDeskPlaces
{
    private readonly Dictionary<Guid, Guid> _rests = [];

    public RestaurantWork(Desk desk, SiteInfo site, StaffInfo person)
    {
        (Desk, Site, Person) = (desk, site, person);
        Data = new FloorData(desk.Client, site, desk.Time, desk.Session);
        Drafts = new OrderDrafts(desk, Data, person);
    }

    /// <summary>Reports that say nothing in a restaurant, because it sells dishes in sizes and has no stock.</summary>
    public IReadOnlyList<string> HiddenReports { get; } = ["SalesByItem", "Stock"];

    public Desk Desk { get; }

    public SiteInfo Site { get; }

    public StaffInfo Person { get; }

    public FloorData Data { get; }

    public OrderDrafts Drafts { get; }

    /// <summary>Where the person was last, so that they find their place again.</summary>
    public Table? LastTable { get; set; }

    public Guid? LastGroup { get; set; }

    /// <summary>Discounts by order, so that nobody types them again after a look at another page.</summary>
    public Dictionary<Guid, DiscountChoice> Discounts { get; } = [];

    /// <summary>Whether guests sit at tables. Without them, everybody who comes is a new order.</summary>
    public bool HasTables => Site.Parts.Contains(RestaurantModule.TableService);

    /// <summary>Whether the person works from the page with all orders. From there, they also go back to it.</summary>
    public bool IsInOrders { get; set; }

    public IReadOnlyList<DeskPage> Pages =>
    [
        HasTables
            ? new(Desk.Words["tables"], DeskKey.F1, () => new FloorScreen(this)) { Owns = s => s is FloorScreen }
            : new(Desk.Words["new-order"], DeskKey.F1, StartOrder) { Owns = s => s is OrderScreen { IsNew: true } },
        new(Desk.Words["orders"], DeskKey.F2, () => new OrdersScreen(this)) { Owns = s => s is OrdersScreen, Counted = () => OrderList.CountOf(this) },
    ];

    public Task RefreshAsync(string? type) => Data.RefreshAsync(type);

    /// <summary>Nothing in an order can change while its invoice is waiting for payment, so that one goes there.</summary>
    public Task OpenOrderAsync(OrderChanges order) =>
        Data.FindOrder(order.OrderId) is { Invoice: not null } invoiced ? PayAsync(invoiced) : Desk.GoAsync(new OrderScreen(this, order));

    /// <summary>Guests who come to a table.</summary>
    public Task OpenNewAsync(Table table) => OpenOrderAsync(Drafts.Create(Channels.DineIn, new() { [OrderAttributes.Table] = $"{table.TableId}" }));

    /// <summary>To the page that shows this order among others.</summary>
    public Task GoBackAsync(bool hasTable) => Desk.GoAsync(hasTable && !IsInOrders ? new FloorScreen(this) : new OrdersScreen(this));

    public Task GoBackAsync(IReadOnlyDictionary<string, string>? attributes) => GoBackAsync(FloorData.TableIdOf(attributes) is not null);

    /// <summary>After a sale, to where the next guests are.</summary>
    public Task GoOnAsync(IReadOnlyDictionary<string, string>? attributes) => HasTables ? GoBackAsync(attributes) : Desk.GoAsync(StartOrder());

    public Task PayAsync(OrderInfo order, PaymentMode? mode = null) => Desk.GoAsync(new PayScreen(this, order, mode));

    public Task PayAsync(Guid orderId) => Data.FindOrder(orderId) is { } order ? PayAsync(order) : Task.CompletedTask;

    /// <summary>The order that a guest's own bill was taken from, so that the next guest can pay.</summary>
    public void RememberSplit(Guid newOrderId, Guid restId) => _rests[newOrderId] = restId;

    public OrderInfo? FindRestOf(Guid orderId) => _rests.TryGetValue(orderId, out var restId) ? Data.FindOrder(restId) : null;

    private OrderScreen StartOrder() => new(this, Drafts.Create(Channels.DineIn, []));

    /// <summary>What an order is called.</summary>
    public string TitleOf(string channel, IReadOnlyDictionary<string, string>? attributes) =>
        PlaceOf(attributes) ?? attributes?.GetValueOrDefault(OrderAttributes.Customer) ?? Desk.Words[channel];

    /// <summary>The table or tables that an order belongs to, or null if it has none.</summary>
    public string? PlaceOf(IReadOnlyDictionary<string, string>? attributes) =>
        OrderTables.NamesOf(OrderTables.Of(attributes), Data.Plan) is { } names ? Desk.Words["table", ("name", names)] : null;

    /// <summary>Who took the order. Nobody of the staff did if guests sent it from their own phone.</summary>
    public string WaiterOf(OrderInfo order) => Data.NameOf(order.Content.Attributes) ?? Desk.Words["by-guest"];

    /// <summary>What the guests have to pay: with tax once the invoice is printed, and before it as the menu says.</summary>
    public static decimal AmountOf(OrderInfo order) => order.Invoice?.Due ?? LineTotals.TotalOf(order.Content.Lines);

    /// <summary>One line of a bill to read.</summary>
    public Row RowOf(SaleLine line) => new(line.Name)
    {
        Subject = line.LineId,
        Count = DeskWords.Count(line.Quantity),
        Detail = OrderDrafts.NoteOf(line) is { Length: > 0 } note ? note : null,
        Value = Desk.Words.Rupees(LineTotals.TotalOf(line)),
    };

    /// <summary>What a discount takes off, or zero.</summary>
    public decimal DiscountOn(Guid orderId, IEnumerable<SaleLine> lines) => Discounts.GetValueOrDefault(orderId)?.AmountOf(LineTotals.TotalOf(lines)) ?? 0;

    /// <summary>How long the guests have been here, or have been waiting to pay.</summary>
    public string Minutes(OrderInfo order) => Minutes(order.Invoice?.IssuedAt ?? order.PlacedAt);

    public string Minutes(DateTimeOffset since) => Desk.Words["minutes", ("count", Data.MinutesSince(since))];
}
