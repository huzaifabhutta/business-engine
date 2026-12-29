using App.Site.Sharing;
using Microsoft.Playwright;
using Modules.Restaurant;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class SharingScreenTests(Browser browser)
{
    [Theory]
    [InlineData(1280, 800, "en")]
    [InlineData(390, 844, "ur")]
    public async Task A_manager_shares_the_program_on_the_main_computer_and_stops_it_again(int width, int height, string language)
    {
        await using var restaurant = await RestaurantNode.OpenAsync(browser);
        restaurant.Node.Change = options => options with { ReadNetworks = () => ["[::1]"], SharingPause = TimeSpan.FromMilliseconds(50) };
        await restaurant.Node.RestartAsync(null, new RestaurantModule());
        await using var manager = await restaurant.AddAsync("Hamza", RestaurantNode.StaffPin, width, height);
        await manager.GoToAsync("Settings");
        await manager.SeesAsync("At the moment, only this computer can connect.");
        await manager.PictureAsync($"sharing-off-{width}");
        await manager.PressAsync("Share over Wi-Fi");
        var address = $"http://[::1]:{restaurant.Node.Node.Address.Port}";
        await manager.SeesAsync(address);

        if (language == "ur") await manager.PressAsync("اردو");
        await manager.PictureAsync($"sharing-on-{width}");
        await manager.Page.GetByRole(AriaRole.Button, new() { Name = language == "ur" ? "شیئر کرنا بند کریں" : "Stop sharing" }).ClickAsync();
        await Assertions.Expect(manager.Page.GetByText(address)).ToHaveCountAsync(0);
        Assert.False(File.Exists(Path.Combine(restaurant.Node.Folder, "shared-over-network")));
    }

    [Fact]
    public async Task A_manager_at_a_tablet_sees_the_address_and_cannot_lock_themselves_out()
    {
        await using var restaurant = await RestaurantNode.OpenAsync(browser);
        restaurant.Node.Change = options => options with { ReadNetworks = () => ["[::1]"], SharingPause = TimeSpan.FromMilliseconds(50) };
        await restaurant.Node.RestartAsync(null, new RestaurantModule());
        await restaurant.Node.Counter.SendAsync(new ShareOverNetwork(true));

        await using var tablet = await browser.OpenAsync(new Uri($"http://{Browser.OtherName}:{restaurant.Node.Node.Address.Port}"));
        await tablet.Page.GotoAsync("/");
        await restaurant.ConnectAsync(tablet, "Hamza", RestaurantNode.StaffPin);
        await tablet.GoToAsync("Settings");
        await tablet.SeesAsync("To connect a tablet, open this address on it:");
        await Assertions.Expect(tablet.Page.GetByText("Stop sharing")).ToHaveCountAsync(0);
    }
}
