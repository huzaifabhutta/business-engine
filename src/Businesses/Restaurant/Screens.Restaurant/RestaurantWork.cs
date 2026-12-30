using App.Desk;
using App.Desk.Parts;
using App.Desk.Payments;
using Engine.Contracts.Orders;
using Engine.Contracts.Security;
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

    public IReadOnlyList<DeskPage> Pages =>
    [
        new(Desk.Words["tables"], DeskKey.F1, () => new FloorScreen(this)),
        new(Desk.Words["others"], DeskKey.F2, () => new OthersScreen(this)),
    ];

    public Task RefreshAsync(string? type) => Data.RefreshAsync(type);

    public Task OpenOrderAsync(OrderChanges order) => Desk.GoAsync(new OrderScreen(this, order));

    /// <summary>To the page that shows this order among others.</summary>
    public Task GoBackAsync(bool hasTable) => Desk.GoAsync(hasTable ? new FloorScreen(this) : new OthersScreen(this));

    public Task GoBackAsync(IReadOnlyDictionary<string, string>? attributes) => GoBackAsync(FloorData.TableIdOf(attributes) is not null);

    public Task PayAsync(OrderInfo order) => Desk.GoAsync(new PayScreen(this, order));

    /// <summary>The order that a guest's own bill was taken from, so that the next guest can pay.</summary>
    public void RememberSplit(Guid newOrderId, Guid restId) => _rests[newOrderId] = restId;

    public OrderInfo? FindRestOf(Guid orderId) => _rests.TryGetValue(orderId, out var restId) ? Data.FindOrder(restId) : null;

    /// <summary>What an order is called.</summary>
    public string TitleOf(string channel, IReadOnlyDictionary<string, string>? attributes) =>
        PlaceOf(attributes) ?? attributes?.GetValueOrDefault(OrderAttributes.Customer) ?? Desk.Words[channel];

    /// <summary>The table or tables that an order belongs to, or null if it has none.</summary>
    public string? PlaceOf(IReadOnlyDictionary<string, string>? attributes) =>
        OrderTables.NamesOf(OrderTables.Of(attributes), Data.Plan) is { } names ? Desk.Words["table", ("name", names)] : null;

    /// <summary>Who took the order. Nobody of the staff did if guests sent it from their own phone.</summary>
    public string WaiterOf(OrderInfo order) => Data.NameOf(order.Content.Attributes) ?? Desk.Words["by-guest"];

    public string Minutes(DateTimeOffset since) => Desk.Words["minutes", ("count", Data.MinutesSince(since))];
}
