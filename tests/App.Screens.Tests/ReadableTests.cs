using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>Whether people can read every page of the staff and press its buttons, measured in the browser.</summary>
[Trait("Speed", "Slow")]
public sealed class ReadableTests(Browser browser)
{
    private static readonly string[] PagesInUrdu = ["میزیں", "ٹیک اوے، فون", "کچن", "آرڈر", "کیش دراز", "رپورٹیں", "مینو", "فلور پلان", "ترتیبات"];

    [Theory]
    [InlineData(390, 844)]
    [InlineData(820, 1180)]
    [InlineData(1280, 800)]
    public async Task Every_page_of_the_staff_can_be_read_and_pressed_in_both_languages(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await waiter.PressTableAsync("1");
        await waiter.PressExactlyAsync("Drinks");
        await waiter.PressAsync("Mint Margarita");
        await waiter.PressAsync("Send order");
        await waiter.SeesAsync("Order sent");
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, width, height, "2");
        foreach (var (language, pages) in new[] { ("en", LookTests.OwnerPages), ("ur", PagesInUrdu) })
        {
            if (language == "ur") await owner.PressExactlyAsync("اردو");
            foreach (var page in pages)
            {
                await owner.GoToAsync(page);
                await Readable.CheckAsync(owner, page);
                await owner.PictureAsync($"look-{width}-{language}-{Array.IndexOf(pages, page)}");
            }

            await owner.GoToAsync(pages[0]);
            await owner.PressTableAsync("1");
            await Assertions.Expect(owner.Page.Locator(".dish").First).ToBeVisibleAsync(new() { Timeout = 5000 });
            await owner.PictureAsync($"look-{width}-{language}-order");
            await Readable.CheckAsync(owner, "order");
            if (width < 641)
            {
                // The pointer stays on the button, as the last touch does on a phone.
                await owner.Page.Locator(".toggle").ClickAsync();
                await owner.PictureAsync($"look-{width}-{language}-ticket");
                await Readable.CheckAsync(owner, "opened order");
            }

            await owner.Page.EvaluateAsync("location.hash = location.hash.replace('order', 'pay')");
            await owner.Page.Locator(".pay-totals button").First.ClickAsync();
            await owner.PictureAsync($"look-{width}-{language}-pay");
            await Readable.CheckAsync(owner, "pay");
        }

        await owner.PressExactlyAsync("سائن آؤٹ");
        await owner.Page.Locator(".people button").First.WaitForAsync();
        await owner.PictureAsync($"look-{width}-people");
        await Readable.CheckAsync(owner, "people");
        await owner.Page.Locator(".people button").First.ClickAsync();
        await owner.PictureAsync($"look-{width}-pin");
        await Readable.CheckAsync(owner, "pin");
    }
}
