using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>Whether every page can be found on each kind of device.</summary>
[Trait("Speed", "Slow")]
public sealed class LookTests(Browser browser)
{
    internal static readonly string[] OwnerPages = ["Tables", "Takeaway and phone", "Kitchen", "Orders", "Cash drawer", "Dashboard", "Reports", "Menu", "Floor plan", "Settings"];

    [Theory]
    [InlineData(390, 844, true)]
    [InlineData(820, 1180, true)]
    [InlineData(1280, 720, false)]
    public async Task Every_page_is_reached_without_scrolling_and_the_person_is_always_shown(int width, int height, bool isAtTheBottom)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, width, height, "2");
        foreach (var page in OwnerPages)
        {
            await owner.GoToAsync(page);
            if (page == "Kitchen")
            {
                // The orders have the whole screen there. The menu says who is signed in.
                await owner.OpenKitchenMenuAsync();
                await Assertions.Expect(owner.Page.Locator("dialog .signed-in")).ToContainTextAsync("Ayesha");
                await Assertions.Expect(owner.Page.Locator("dialog .leave")).ToBeInViewportAsync(new() { Ratio = 1 });
                await owner.CloseSheetAsync();
                continue;
            }

            await Assertions.Expect(owner.Page.Locator(".who")).ToContainTextAsync("Ayesha");
            await Assertions.Expect(owner.Page.Locator(".who .person")).ToBeInViewportAsync(new() { Ratio = 1 });
            foreach (var link in await owner.Page.Locator("header nav > *").AllAsync())
                if (await link.IsVisibleAsync()) await Assertions.Expect(link).ToBeInViewportAsync(new() { Ratio = 1 });
        }

        var place = await owner.Page.Locator("header nav").BoundingBoxAsync();
        Assert.Equal(isAtTheBottom, place!.Y > height / 2);
        await owner.PressExactlyAsync("Sign out");
        await owner.SeesAsync("Select your account");
    }
}
