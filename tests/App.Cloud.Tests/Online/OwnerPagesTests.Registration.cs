using Microsoft.Playwright;

namespace App.Cloud.Tests.Online;

public sealed partial class OwnerPagesTests
{
    [Fact]
    public async Task An_owner_registers_a_business_on_a_phone_and_gets_the_code_for_the_computer()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var phone = await browser.OpenAsync(cloud.Node.Address, 390, 844);
        await phone.Page.GotoAsync("/");
        await phone.Page.GetByRole(AriaRole.Link, new() { Name = "Register a business" }).ClickAsync();
        await phone.SeesAsync("Register the first branch here.");
        await CheckAsync(phone, "owner-40-register");
        await phone.Page.GetByLabel("Business name").FillAsync("Karachi Darbar");
        await phone.Page.GetByLabel("Address").FillAsync("Main Boulevard");
        await phone.Page.GetByLabel("Province").SelectOptionAsync("Sindh");
        await phone.Page.GetByLabel("Owner name").FillAsync("Nadia");
        await phone.PressExactlyAsync("Register");
        await phone.SeesAsync("Welcome, Nadia");
        await FillInJoinAsync(cloud, phone);

        // Nothing has been sold yet, and the way to the computer is on every page.
        await phone.Page.Locator(".last-contact a").ClickAsync();
        await phone.SeesAsync("No computer is connected yet.");
        await phone.PressAsync("Create code");
        await Assertions.Expect(phone.Page.Locator(".support-code")).ToHaveTextAsync(CodeOfComputer());
        await CheckAsync(phone, "owner-41-code");
        await phone.Page.Keyboard.PressAsync("Escape");
        await phone.SeesAsync("A code is valid until");
        await CheckAsync(phone, "owner-42-access");
    }

    [Fact]
    public async Task With_two_kinds_of_business_the_owner_selects_one_and_sees_which_program_to_install()
    {
        await using var cloud = await OnlineCloud.StartWithTwoKindsAsync(server);
        await using var phone = await browser.OpenAsync(cloud.Node.Address, 390, 844);
        await phone.Page.GotoAsync("/#/register");
        await phone.Page.GetByLabel("Business name").FillAsync("Corner Kiosk");
        await phone.Page.GetByLabel("Address").FillAsync("Mall Road");
        await phone.Page.GetByLabel("Owner name").FillAsync("Bilal");
        await phone.PressExactlyAsync("Register");
        await Assertions.Expect(phone.Page.GetByLabel("Type of business")).ToBeFocusedAsync();
        await CheckAsync(phone, "owner-44-register-kind");
        await phone.Page.GetByLabel("Type of business").SelectOptionAsync("Kiosk");
        await phone.PressExactlyAsync("Register");
        await phone.SeesAsync("Welcome, Bilal");
        await FillInJoinAsync(cloud, phone);
        await phone.Page.Locator(".last-contact a").ClickAsync();
        await phone.SeesAsync("Install Kiosk Engine on the main computer");
        await CheckAsync(phone, "owner-45-access-kiosk");
    }

    [Fact]
    public async Task A_business_is_registered_in_Urdu()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var phone = await browser.OpenAsync(cloud.Node.Address, 390, 844);
        await phone.Page.GotoAsync("/");
        await phone.PressExactlyAsync("اردو");
        await phone.Page.GetByRole(AriaRole.Link, new() { Name = "کاروبار رجسٹر کریں" }).ClickAsync();
        await Assertions.Expect(phone.Page.Locator("[name=business]")).ToBeVisibleAsync();
        await CheckAsync(phone, "owner-43-register-urdu");
        await phone.Page.Locator("[name=business]").FillAsync("کراچی دربار");
        await phone.Page.Locator("[name=address]").FillAsync("گلبرگ");
        await phone.Page.Locator("[name=owner]").FillAsync("نادیہ");
        await phone.Page.Locator("form .main").ClickAsync();
        await phone.SeesAsync("خوش آمدید");
        Assert.Equal(1, await cloud.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM site_settings WHERE version = 0 AND settings_json LIKE '%\"language\":\"ur\"%'"));
    }

    [System.Text.RegularExpressions.GeneratedRegex("^([A-Z2-7]{4}-){3}[A-Z2-7]{4}$")]
    private static partial System.Text.RegularExpressions.Regex CodeOfComputer();
}
