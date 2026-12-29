using Engine.Contracts.Modules;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Items;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;

namespace Engine.Storage.Tests.Modules.Restaurant;

/// <summary>A small restaurant: two tables, karahi in two sizes with two extras, and naan in one size.</summary>
internal sealed class Diner : IAsyncDisposable
{
    private Diner(Till till) => Till = till;

    public Till Till { get; }

    public TestSite Site => Till.Site;

    public Area Hall { get; } = new(Guid.NewGuid(), "Hall", 1, true);

    public Table One { get; private set; } = null!;

    public Table Two { get; private set; } = null!;

    public MenuGroup Main { get; } = new(Guid.NewGuid(), "Main", 1, true);

    public MenuGroup Bread { get; } = new(Guid.NewGuid(), "Bread", 2, true);

    public Item Karahi { get; } = Sample.Item("K", "Chicken Karahi", 950);

    public Item Naan { get; } = Sample.Item("N", "Naan", 40);

    public DishSize Half { get; } = new(Guid.NewGuid(), "Half", 950);

    public DishSize Full { get; } = new(Guid.NewGuid(), "Full", 1_800);

    public DishSize Plain { get; } = new(Guid.NewGuid(), null, 40);

    public Extra Butter { get; private set; } = null!;

    public Extra Spicy { get; private set; } = null!;

    public Dish KarahiDish => new(Karahi.ItemId, Main.GroupId, 1, true, [Half, Full]);

    public Dish NaanDish => new(Naan.ItemId, Bread.GroupId, 1, true, [Plain]);

    public static async Task<Diner> OpenAsync(DatabaseKind kind, PostgresServer server, params IModule[] others)
    {
        var site = await TestSite.CreateAsync(kind, server, [new RestaurantModule(), .. others]);
        var diner = new Diner(await Till.OpenAsync(site, [RestaurantModule.ModuleName, .. others.Select(m => m.Name)]));
        await diner.FillAsync();
        return diner;
    }

    /// <summary>The same restaurant at a site that is there already. Whoever made the site also ends it.</summary>
    public static async Task<Diner> FillAsync(Till till)
    {
        var diner = new Diner(till);
        till.Site.Role = StaffRole.Owner;
        await diner.FillAsync();
        return diner;
    }

    public static SaleLine Line(Item dish, DishSize size, decimal quantity = 1, params Extra[] extras) =>
        Till.Line(dish, quantity) with
        {
            VariantId = size.SizeId,
            UnitPrice = size.Price + extras.Sum(e => e.Price),
            Attributes = extras.Length == 0 ? null : new Dictionary<string, string> { [LineAttributes.Extras] = string.Join(',', extras.Select(e => e.ExtraId)) },
        };

    public OrderDraft Order(Table table, params SaleLine[] lines) => new(
        Guid.NewGuid(), Channels.DineIn, lines, new Fulfilment(FulfilmentMethod.Immediate, null, null, null), [],
        new Dictionary<string, string> { [OrderAttributes.Table] = $"{table.TableId}", [OrderAttributes.Waiter] = $"{Site.User}" });

    /// <summary>Opens a kitchen with a screen and a printer for the main dishes, and a tandoor with only a printer for bread.</summary>
    public async Task<(Place Kitchen, Place Tandoor)> OpenKitchensAsync()
    {
        var kitchen = new Place(Guid.NewGuid(), "Kitchen", 1, true, true, true, [Main.GroupId]);
        var tandoor = new Place(Guid.NewGuid(), "Tandoor", 2, false, true, true, [Bread.GroupId]);
        var role = Site.Role;
        Site.Role = StaffRole.Owner;
        await Till.SendAsync(new SavePlace(kitchen));
        await Till.SendAsync(new SavePlace(tandoor));
        Site.Role = role;
        return (kitchen, tandoor);
    }

    /// <summary>The reason that the module gives, for the person at the screen.</summary>
    public async Task<string> ReasonAsync(OrderDraft order, int? basedOn = null)
    {
        var refusal = await Assert.ThrowsAsync<Contracts.Commands.CommandRefusedException>(async () =>
        {
            if (basedOn is { } version) await Till.SendAsync(new ChangeOrder(order, version));
            else await Till.SendAsync(new PlaceOrder(order));
        });
        Assert.Equal("order.refused-by-module", refusal.Code);
        return refusal.Message;
    }

    public ValueTask DisposeAsync() => Till.DisposeAsync();

    private async Task FillAsync()
    {
        One = new Table(Guid.NewGuid(), Hall.AreaId, "1", 4, true);
        Two = new Table(Guid.NewGuid(), Hall.AreaId, "2", 6, true);
        Butter = new Extra(Guid.NewGuid(), "Butter", 120, true, [Main.GroupId]);
        Spicy = new Extra(Guid.NewGuid(), "Very spicy", 0, true, [Main.GroupId]);
        await Till.SendAsync(new SaveArea(Hall));
        await Till.SendAsync(new SaveTable(One));
        await Till.SendAsync(new SaveTable(Two));
        await Till.SendAsync(new SaveMenuGroup(Main));
        await Till.SendAsync(new SaveMenuGroup(Bread));
        await Till.SendAsync(new SaveItem(Karahi));
        await Till.SendAsync(new SaveItem(Naan));
        await Till.SendAsync(new SaveDish(KarahiDish));
        await Till.SendAsync(new SaveDish(NaanDish));
        await Till.SendAsync(new SaveExtra(Butter));
        await Till.SendAsync(new SaveExtra(Spicy));
        Site.Role = StaffRole.Operator;
    }
}
