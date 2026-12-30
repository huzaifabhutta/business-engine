using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>Whether people can read every page of the staff and press its buttons, measured in the browser on four kinds of devices.</summary>
[Trait("Speed", "Slow")]
public sealed class ReadableTests(Browser browser)
{
    private static readonly string[] PagesInUrdu = ["میزیں", "ٹیک اوے، فون", "کچن", "آرڈر", "کیش دراز", "رپورٹیں", "تجزیہ", "مینو", "فلور پلان", "ترتیبات"];

    [Theory]
    [InlineData("en")]
    [InlineData("ur")]
    public async Task Every_page_of_the_staff_can_be_read_and_pressed_on_every_device(string language)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await waiter.PressTableAsync("1");
        await waiter.PressExactlyAsync("Drinks");
        await waiter.PressAsync("Mint Margarita");
        await waiter.PressAsync("Send order");
        await waiter.SeesAsync("Order sent");
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, station: "2");
        if (language == "ur") await owner.PressExactlyAsync("اردو");
        string[] pages = language == "ur" ? PagesInUrdu : [.. LookTests.OwnerPages, "Insights"];
        foreach (var page in pages)
        {
            await owner.GoToAsync(page);
            await Readable.CheckAsync(owner, page, $"look-{language}-{Array.IndexOf(pages, page)}");
        }

        await owner.GoToAsync(pages[0]);
        await owner.PressTableAsync("1");
        await Assertions.Expect(owner.Page.Locator(".sale-item").First).ToBeVisibleAsync(new() { Timeout = 5000 });
        await Readable.CheckAsync(owner, "order", $"look-{language}-order");

        // On a phone, the order opens over the menu. The pointer stays on the button, as the last touch does there.
        await owner.Page.SetViewportSizeAsync(390, 844);
        await owner.Page.Locator(".toggle").ClickAsync();
        await Readable.CheckAsync(owner, "opened order", $"look-{language}-ticket");

        await owner.Page.EvaluateAsync("location.hash = location.hash.replace('order', 'pay')");
        await owner.Page.Locator(".pay-totals button").First.ClickAsync();
        await Readable.CheckAsync(owner, "pay", $"look-{language}-pay");

        await owner.Page.SetViewportSizeAsync(1280, 800);
        await owner.PressExactlyAsync(language == "ur" ? "سائن آؤٹ" : "Sign out");
        await owner.Page.Locator(".people button").First.WaitForAsync();
        await Readable.CheckAsync(owner, "people", $"look-{language}-people");
        await owner.Page.Locator(".people button").First.ClickAsync();
        await Readable.CheckAsync(owner, "pin", $"look-{language}-pin");
    }
}
