using App.Desk.Parts;
using Engine.Contracts.Security;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;

namespace App.Desk.Restaurant;

/// <summary>What the screens of a restaurant share while one person works.</summary>
internal sealed class RestaurantWork
{
    public RestaurantWork(Desk desk, SiteInfo site, StaffInfo person)
    {
        (Desk, Person) = (desk, person);
        Data = new FloorData(desk.Client, site, desk.Time, desk.Session);
        Drafts = new OrderDrafts(desk, Data, person);
    }

    public Desk Desk { get; }

    public StaffInfo Person { get; }

    public FloorData Data { get; }

    public OrderDrafts Drafts { get; }

    /// <summary>Where the person was last, so that they find their place again.</summary>
    public Table? LastTable { get; set; }

    public Guid? LastGroup { get; set; }

    public IReadOnlyList<DeskPage> Pages =>
    [
        new(Desk.Words["tables"], DeskKey.F1, () => new FloorScreen(this)),
        new(Desk.Words["others"], DeskKey.F2, () => new OthersScreen(this)),
    ];

    public Task RefreshAsync(string? type) => Data.RefreshAsync(type);

    public Task OpenOrderAsync(OrderChanges order) => Desk.GoAsync(new OrderScreen(this, order));

    /// <summary>To the page that shows this order among others.</summary>
    public Task GoBackAsync(bool hasTable) => Desk.GoAsync(hasTable ? new FloorScreen(this) : new OthersScreen(this));

    /// <summary>What an order is called.</summary>
    public string TitleOf(string channel, IReadOnlyDictionary<string, string>? attributes) =>
        Data.TableOf(attributes) is { } table ? Desk.Words["table", ("name", table.Name)] : attributes?.GetValueOrDefault(OrderAttributes.Customer) ?? Desk.Words[channel];

    public string Minutes(DateTimeOffset since) => Desk.Words["minutes", ("count", Data.MinutesSince(since))];
}
