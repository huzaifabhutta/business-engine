using App.Cloud.Tests.Requests;
using App.Screens.Tests;
using Engine.Contracts.Devices;
using Engine.Contracts.Security;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Modules.Restaurant;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;
using Modules.SelfOrdering;
using Modules.SelfOrdering.Spots;

namespace App.Cloud.Tests.Guests;

/// <summary>A restaurant with a code on each of its two tables, its own program and the cloud.</summary>
internal sealed class GuestPlace : IAsyncDisposable
{
    private const string Pin = "73164208";
    private readonly HashSet<StaffRole> _known = [];

    public HandoverSite Site { get; private set; } = null!;

    public Diner Diner { get; private set; } = null!;

    /// <summary>What is printed for the first table.</summary>
    public string One { get; private set; } = string.Empty;

    /// <summary>What is printed for the second table.</summary>
    public string Two { get; private set; } = string.Empty;

    public static async Task<GuestPlace> OpenAsync(PostgresServer server)
    {
        var place = new GuestPlace();
        place.Site = await HandoverSite.StartAsync(server, place.FillAsync, new SelfOrderingModule());
        return place;
    }

    public GuestPhone Phone(string code) => new(Site.Cloud.Address, code);

    /// <summary>One of the staff in a browser at the site. With the code of a station, it takes payments.</summary>
    public async Task<Tablet> SignInAsync(Browser browser, string name, StaffRole role, string? station = null, int width = 1280, int height = 800)
    {
        Site.Pair.Till.Site.Role = StaffRole.Owner;

        // A new PIN signs the person out everywhere else.
        if (_known.Add(role)) await Site.SendAsync(new SetPin(Site.Pair.Till.Site.Staff[role], new SecretText(Pin)));
        var tablet = await browser.OpenAsync(Site.Address, width, height);
        await tablet.Page.GotoAsync("/");
        await tablet.FillAsync("Name of this device", "Tablet");
        await tablet.PressAsync("Ask for approval");
        await tablet.SeesAsync("Waiting for approval");
        foreach (var device in (await Site.AskAsync(new ListDevices())).Where(d => d.State == DeviceState.Waiting))
            await Site.SendAsync(new ApproveDevice(device.DeviceId, station));
        await tablet.SeesAsync("Who are you?");
        await tablet.SignInAsync(name, Pin);
        return tablet;
    }

    public async ValueTask DisposeAsync() => await Site.DisposeAsync();

    private async Task FillAsync(Till till)
    {
        Diner = await Diner.FillAsync(till);
        till.Site.Role = StaffRole.Owner;
        (One, Two) = (await SaveAsync(Diner.One), await SaveAsync(Diner.Two));

        Task<string> SaveAsync(Table table) => till.SendAsync(new SaveSpot(
            new Spot(table.TableId, $"Table {table.Name}", Channels.DineIn, new Dictionary<string, string> { [OrderAttributes.Table] = $"{table.TableId}" }, true)));
    }
}
