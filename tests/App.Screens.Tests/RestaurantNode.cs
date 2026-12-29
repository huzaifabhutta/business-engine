using App.Site.Tests;
using Engine.Contracts.Devices;
using Engine.Contracts.Security;
using Engine.Runtime.Items;
using Engine.Storage.Tests;
using Modules.Restaurant;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Tables;

namespace App.Screens.Tests;

/// <summary>A site node with a small restaurant, and tablets for it.</summary>
internal sealed class RestaurantNode : IAsyncDisposable
{
    public const string OwnerPin = "48291537";
    public const string StaffPin = "73164208";
    private readonly Browser _browser;
    private readonly List<Tablet> _tablets = [];

    private RestaurantNode(Browser browser, TestNode node) => (_browser, Node) = (browser, node);

    public TestNode Node { get; }

    public static async Task<RestaurantNode> OpenAsync(Browser browser, bool isFilled = true, Uri? taxService = null)
    {
        var restaurant = new RestaurantNode(browser, await TestNode.OpenAsync(taxService, new RestaurantModule()));
        await restaurant.Node.Counter.SendAsync(new SetPin(restaurant.Node.Staff[StaffRole.Operator], new SecretText(StaffPin)));
        await restaurant.Node.Counter.SendAsync(new SetPin(restaurant.Node.Staff[StaffRole.Manager], new SecretText(StaffPin)));
        if (isFilled) await restaurant.FillAsync();
        return restaurant;
    }

    /// <summary>A browser that nobody knows yet.</summary>
    public async Task<Tablet> AddUnknownAsync(int width = 1280, int height = 800)
    {
        var tablet = await _browser.OpenAsync(Node.Node.Address, width, height);
        _tablets.Add(tablet);
        await tablet.Page.GotoAsync("/");
        return tablet;
    }

    /// <summary>An approved tablet with someone signed in. With the code of a station, it has a drawer and takes payments.</summary>
    public async Task<Tablet> AddAsync(string person, string pin, int width = 1280, int height = 800, string? station = null)
    {
        var tablet = await AddUnknownAsync(width, height);
        await tablet.FillAsync("Name of this device", $"Tablet {_tablets.Count}");
        await tablet.PressAsync("Ask for approval");
        await tablet.SeesAsync("Waiting for approval");
        foreach (var device in (await Node.Counter.AskAsync(new ListDevices())).Where(d => d.State == DeviceState.Waiting))
            await Node.Counter.SendAsync(new ApproveDevice(device.DeviceId, station));
        await tablet.SeesAsync("Who are you?");
        await tablet.SignInAsync(person, pin);
        return tablet;
    }

    /// <summary>A kitchen for food and a bar for drinks, both with a screen.</summary>
    public async Task OpenKitchensAsync()
    {
        var groups = (await Node.Counter.AskAsync(new ReadMenu())).Groups;
        var drinks = groups.Single(g => g.Name == "Drinks").GroupId;
        await Node.Counter.SendAsync(new SavePlace(new Place(Guid.NewGuid(), "Main kitchen", 1, true, false, true, [.. groups.Select(g => g.GroupId).Where(g => g != drinks)])));
        await Node.Counter.SendAsync(new SavePlace(new Place(Guid.NewGuid(), "Bar", 2, true, false, true, [drinks])));
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var tablet in _tablets) await tablet.DisposeAsync();
        await Node.DisposeAsync();
    }

    private async Task FillAsync()
    {
        var (hall, roof) = (new Area(Guid.NewGuid(), "Hall", 1, true), new Area(Guid.NewGuid(), "Roof", 2, true));
        await Node.Counter.SendAsync(new SaveArea(hall));
        await Node.Counter.SendAsync(new SaveArea(roof));
        for (var i = 1; i <= 12; i++)
            await Node.Counter.SendAsync(new SaveTable(new Table(Guid.NewGuid(), i <= 8 ? hall.AreaId : roof.AreaId, $"{i}", i % 3 == 0 ? 8 : 4, true)));

        var main = await AddGroupAsync("Karahi & Handi", 1);
        var bread = await AddGroupAsync("Tandoor", 2);
        var drinks = await AddGroupAsync("Drinks", 3);
        await AddDishAsync(main, 1, "Chicken Karahi", ("Half", 950), ("Full", 1_800));
        await AddDishAsync(main, 2, "Mutton Karahi", ("Half", 1_750), ("Full", 3_400));
        await AddDishAsync(main, 3, "Paneer Handi", ("Half", 890), ("Full", 1_650));
        await AddDishAsync(bread, 1, "Naan", (null, 40));
        await AddDishAsync(bread, 2, "Roghni Naan", (null, 90));
        await AddDishAsync(drinks, 1, "Mint Margarita", (null, 280));
        await Node.Counter.SendAsync(new SaveExtra(new Extra(Guid.NewGuid(), "Butter", 120, true, [main])));
        await Node.Counter.SendAsync(new SaveExtra(new Extra(Guid.NewGuid(), "Boneless", 250.50m, true, [main])));
    }

    private Task<Guid> AddGroupAsync(string name, int position) => Node.Counter.SendAsync(new SaveMenuGroup(new MenuGroup(Guid.NewGuid(), name, position, true)));

    private async Task AddDishAsync(Guid group, int position, string name, params (string? Name, decimal Price)[] sizes)
    {
        var item = Sample.Item($"{group:N}"[^4..] + position, name, sizes.Min(s => s.Price));
        await Node.Counter.SendAsync(new SaveItem(item));
        await Node.Counter.SendAsync(new SaveDish(new Dish(item.ItemId, group, position, true, [.. sizes.Select(s => new DishSize(Guid.NewGuid(), s.Name, s.Price))])));
    }
}
