using Microsoft.Playwright;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class ProfileScreenTests(Browser browser)
{
    [Theory]
    [InlineData(390, 844)]
    [InlineData(820, 1180)]
    [InlineData(1280, 800)]
    public async Task An_owner_corrects_the_profile_and_the_rates_and_the_next_bill_has_both(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await CashScreenTests.PayInCashAsync(counter, "4", naan: 1);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, width, height);
        await owner.OpenSetupAsync("Business profile");
        await Assertions.Expect(owner.Page.GetByLabel("Business name")).ToHaveValueAsync("Sample Business");
        await owner.SeesAsync("LHR");
        await owner.FillAsync("Business name", "Karachi Grill");
        await owner.FillAsync("Address", "12 Main Boulevard, Lahore");
        await owner.FillAsync("Tax registration number", "1234567-8");
        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("Saved. The changes appear on new receipts.");
        await Assertions.Expect(owner.Page.GetByLabel("Business name")).ToHaveValueAsync("Karachi Grill");

        await owner.PressAsync("Set new rates");
        await owner.FillAsync("Cash payments (%)", "100.5");
        await SaveRatesAsync(owner);
        await Assertions.Expect(owner.Page.Locator("dialog")).ToBeVisibleAsync();
        await owner.FillAsync("Cash payments (%)", "15");
        await owner.PictureAsync($"profile-rates-{width}");
        await SaveRatesAsync(owner);
        var rates = owner.Page.Locator(".rate");
        await Assertions.Expect(rates).ToHaveCountAsync(4);
        await Assertions.Expect(rates.First).ToContainTextAsync("15%");
        await Assertions.Expect(rates.First).ToContainTextAsync("Current");
        await Assertions.Expect(rates.Last).ToContainTextAsync("Replaced");
        await FitsAsync(owner);
        await owner.PictureAsync($"profile-en-{width}");
        await Readable.CheckAsync(owner, "business profile");
        await owner.PressAsync("اردو");
        await owner.SeesAsync("ٹیکس کی شرحیں");
        await FitsAsync(owner);
        await owner.PictureAsync($"profile-ur-{width}");
        await Readable.CheckAsync(owner, "business profile in Urdu");

        await CashScreenTests.PayInCashAsync(counter, "5", naan: 0);
        await counter.GoToAsync("Orders");
        await ReceiptHasAsync(counter, "LHR-2-000002", "Karachi Grill", "15%");
        await ReceiptHasAsync(counter, "LHR-2-000001", "Sample Business", "16%");
    }

    [Fact]
    public async Task Settings_that_are_managed_online_are_shown_without_a_way_to_change_them()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await owner.Page.RouteAsync("**/ReadSiteProfile", async route =>
        {
            var answer = await route.FetchAsync();
            var text = await answer.TextAsync();
            Assert.Contains("\"isManagedOnline\":false", text, StringComparison.Ordinal);
            await route.FulfillAsync(new() { Response = answer, Body = text.Replace("\"isManagedOnline\":false", "\"isManagedOnline\":true", StringComparison.Ordinal) });
        });
        await owner.OpenSetupAsync("Business profile");
        await owner.SeesAsync("This setting is managed online.");
        await Assertions.Expect(owner.Page.GetByLabel("Business name")).ToBeDisabledAsync();
        await Assertions.Expect(owner.Page.Locator(".setup button")).ToHaveCountAsync(0);

        // A PIN never leaves the site, so it is still set here.
        await owner.OpenSetupAsync("Employees");
        await owner.SeesAsync("This setting is managed online.");
        await Assertions.Expect(owner.Page.Locator(".setup button")).ToHaveCountAsync(3);
        await owner.PressAsync("New PIN: Sana");
    }

    [Fact]
    public async Task A_manager_finds_only_the_devices_behind_the_settings()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        await manager.GoToAsync("Settings");
        await manager.SeesAsync("This device");
        await Assertions.Expect(manager.Page.Locator(".tabs")).ToHaveCountAsync(0);
        await manager.Page.EvaluateAsync("location.hash = '#/profile'");
        await Assertions.Expect(manager.Page.Locator(".page-dashboard")).ToBeVisibleAsync();
    }

    private static async Task ReceiptHasAsync(Tablet counter, string number, params string[] words)
    {
        await counter.PressAsync(number);
        await counter.PressExactlyAsync("Reprint receipt");
        foreach (var word in words) await Assertions.Expect(PayScreenTests.Receipt(counter)).ToContainTextAsync(word);
        await counter.PressExactlyAsync("Done");
    }

    private static Task SaveRatesAsync(Tablet owner) => owner.Page.Locator("dialog").GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();

    private static async Task FitsAsync(Tablet tablet) =>
        Assert.True(await tablet.Page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"));
}
