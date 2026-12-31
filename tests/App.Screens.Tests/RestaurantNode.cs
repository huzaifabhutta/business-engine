using App.Site;
using App.Site.Tests;
using Engine.Contracts.Devices;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Items;
using Engine.Storage.Tests;
using Modules.Restaurant;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;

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

    public static async Task<RestaurantNode> OpenAsync(Browser browser, bool isFilled = true, Uri? taxService = null, Func<SiteNodeOptions, SiteNodeOptions>? change = null)
    {
        var restaurant = new RestaurantNode(browser, await TestNode.OpenAsync(taxService, change, new RestaurantModule()));
        await restaurant.Node.Counter.SendAsync(new SetPin(restaurant.Node.Staff[StaffRole.Operator], new SecretText(StaffPin)));
        await restaurant.Node.Counter.SendAsync(new SetPin(restaurant.Node.Staff[StaffRole.Manager], new SecretText(StaffPin)));
        if (isFilled) await SmallRestaurant.FillAsync(restaurant.Node.Counter);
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
        await ConnectAsync(tablet, person, pin, station);
        return tablet;
    }

    /// <summary>Approves a browser that shows the first page, and signs someone in there.</summary>
    public async Task ConnectAsync(Tablet tablet, string person, string pin, string? station = null)
    {
        await tablet.FillAsync("Device name", $"Tablet {_tablets.Count}");
        await tablet.PressAsync("Request approval");
        await tablet.SeesAsync("Waiting for approval");
        foreach (var device in (await Node.Counter.AskAsync(new ListDevices())).Where(d => d.State == DeviceState.Waiting))
            await Node.Counter.SendAsync(new ApproveDevice(device.DeviceId, station));
        await tablet.SeesAsync("Select your account");
        await tablet.SignInAsync(person, pin);
    }

    /// <summary>Approves a browser that shows the first page as a display, where nobody signs in.</summary>
    public async Task ConnectDisplayAsync(Tablet tablet)
    {
        await tablet.FillAsync("Device name", "Display");
        await tablet.PressAsync("Request approval");
        await tablet.SeesAsync("Waiting for approval");
        var device = (await Node.Counter.AskAsync(new ListDevices())).Single(d => d.State == DeviceState.Waiting);
        await Node.Counter.SendAsync(new ApproveDevice(device.DeviceId, null, DeviceUse.Display));
        await tablet.Page.WaitForURLAsync("**/kitchen");
    }

    /// <summary>Puts dishes on the menu and sells them on one bill in cash.</summary>
    /// <returns>What was paid, with tax.</returns>
    public async Task<decimal> SellAsync(params IEnumerable<(string Name, decimal Price, decimal Quantity)> dishes)
    {
        var group = (await Node.Counter.AskAsync(new ReadMenu())).Groups[0].GroupId;
        var lines = new List<SaleLine>();
        foreach (var (name, price, quantity) in dishes)
        {
            var item = Sample.Item($"L{lines.Count}", name, price);
            var size = new DishSize(Guid.NewGuid(), null, price);
            await Node.SendInsideAsync(new SaveItem(item));
            await Node.SendInsideAsync(new SaveDish(new Dish(item.ItemId, group, lines.Count, true, [size])));
            lines.Add(new SaleLine(Guid.NewGuid(), item.ItemId, size.SizeId, null, name, quantity, price, 0, item.TaxCategory));
        }

        var total = (await Node.Counter.AskAsync(new PriceSale(lines, 0))).Cash.Total;
        await Node.SendInsideAsync(new CompleteSale(new SaleDraft(Guid.NewGuid(), null, lines, 0, [new Payment(PaymentMethod.Cash, total, null)])));
        return total;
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
}
