using System.Globalization;
using System.Text.Json;
using App.Desk.Parts;
using App.Desk.Tests;
using App.Shipped;
using App.Site.Tests;
using Engine.Core.Taxes;
using Engine.Runtime.Json;
using Engine.Runtime.Settings;


namespace App.Desk.Control.Tests;

public sealed class SetUpTests
{
    private const string Pin = "5937";

    [Fact]
    public async Task An_owner_sets_up_a_new_computer_and_is_signed_in()
    {
        await using var node = await TestNode.StartAsync([.. ShippedModules.All]);
        var store = new MemoryStore();
        await using (var owner = await Cashier.StartAsync(node.Node.Address, store))
        {
            await owner.SeesAsync("do not set it up again");
            await FillInAsync(owner);
            await owner.PressAsync(DeskKey.Enter);

            // It is shown once by itself. Later, it is in the control panel.
            await owner.SeesAsync("Write it on paper and keep it away from this computer.");
            await owner.SeesAsync(await File.ReadAllTextAsync(Path.Combine(node.Folder, "recovery-key"), TestContext.Current.CancellationToken));
            await owner.WriteDownKeyAsync();
            await owner.SeesAsync("Karachi Darbar · Nadia");
        }

        var settings = await ReadSettingsAsync(node);

        // Strangers can only order once somebody has switched it on.
        Assert.Equal(["restaurant"], settings.Modules);
        Assert.Equal(("Karachi Darbar", "Karachi Darbar", "GUL2", "Main Boulevard"), (settings.BusinessName, settings.SiteName, settings.SiteCode, settings.Address));
        Assert.Equal((OperatingMode.Test, "en", new TaxAuthority("PRA", DiscountBasis.TaxAfterDiscount)), (settings.Mode, settings.Language, settings.Authority));
        Assert.Equal(["Cash 16%", "Digital 8%"], settings.TaxRules.Select(r => $"{r.PaymentKind} {r.Rate}"));
        Assert.All(settings.TaxRules, r => Assert.Null(r.Confirmation));

        // This computer needs nobody's approval, and only the PIN opens it the next time.
        await using var again = await Cashier.StartAsync(node.Node.Address, store);
        await again.SignInAsync("Nadia", Pin);
    }

    [Fact]
    public async Task Wrong_entries_are_explained_at_once_and_nothing_is_saved()
    {
        await using var node = await TestNode.StartAsync([.. ShippedModules.All]);
        var line = new BadLine();
        await using var owner = await Cashier.StartAsync(node.Node.Address, line: line);
        await owner.SeesAsync("Business profile, step 1 of 4");
        await owner.PressInVainAsync(DeskKey.Enter);
        await FillInFirstStepAsync(owner, code: "A-1");
        await owner.SeesAsync("! Enter a code of 1 to 10 capital letters or digits.");
        await owner.GoToAsync("Branch code");
        await owner.ReplaceAsync("A1");
        await owner.PressAsync(DeskKey.Enter);

        // Nobody looked up the rates of this area, so the owner has to enter them.
        await owner.SeesAsync("Taxes, step 2 of 4");
        await owner.PressAsync(DeskKey.Right, DeskKey.Right, DeskKey.Right);
        await owner.PressInVainAsync(DeskKey.Enter);
        await owner.GoToAsync("Sales tax, cash (%)");
        await owner.TypeAsync("160");
        await owner.GoToAsync("Sales tax, card and digital (%)");
        await owner.TypeAsync("0");
        await owner.PressAsync(DeskKey.Enter);
        await owner.SeesAsync("! Enter a tax rate from 0 to 100");
        await owner.GoToAsync("Sales tax, cash (%)");
        await owner.ReplaceAsync("15.5");
        await owner.PressAsync(DeskKey.Enter);

        await FillInOwnerAsync(owner, "12");
        await owner.SeesAsync("! Enter a PIN of 4 to 8 digits.");
        await owner.GoToAsync("PIN");
        await owner.ReplaceAsync(Pin);
        await owner.PressAsync(DeskKey.Enter);
        await owner.TypeAsync("5938");
        await owner.PressAsync(DeskKey.Enter);
        await owner.SeesAsync("! The PINs do not match.");
        Assert.Equal(0, line.Count("/SetUpSite"));

        // Going back keeps what was entered.
        await owner.PressAsync(DeskKey.Escape);
        Assert.Contains("[15.5]", await owner.ReadAsync(), StringComparison.Ordinal);
        await owner.PressAsync(DeskKey.Enter);
        await owner.GoToAsync("PIN");
        await owner.TypeAsync(Pin);
        await owner.PressAsync(DeskKey.Enter);
        await owner.TypeAsync(Pin);
        await owner.PressAsync(DeskKey.Enter);
        await owner.WriteDownKeyAsync();
        await owner.SeesAsync("Karachi Darbar · Nadia");
        Assert.Equal(["Cash 15.5%", "Digital 0%"], (await ReadSettingsAsync(node)).TaxRules.Select(r => $"{r.PaymentKind} {r.Rate}"));
    }

    [Fact]
    public async Task A_lost_answer_never_makes_a_second_business()
    {
        await using var node = await TestNode.StartAsync([.. ShippedModules.All]);
        var line = new BadLine { Only = "/SetUpSite" };
        await using var owner = await Cashier.StartAsync(node.Node.Address, line: line);
        await owner.SeesAsync("Business profile, step 1 of 4");
        await FillInAsync(owner);
        line.Lost = 3;
        await owner.PressAsync(DeskKey.Enter);
        await owner.SeesAsync("! ");
        await owner.PressAsync(DeskKey.Enter);
        await owner.WriteDownKeyAsync();
        await owner.SeesAsync("Karachi Darbar · Nadia");
        Assert.Equal(4, line.Count("/SetUpSite"));
        Assert.Single(line.Requests.Where(r => r.Path.EndsWith("/SetUpSite", StringComparison.Ordinal)).Select(r => r.CommandId).Distinct());
        Assert.Equal(1, await CountSettingsAsync(node));
    }

    [Fact]
    public async Task The_work_begins_also_when_the_network_was_gone_just_after_the_set_up()
    {
        await using var node = await TestNode.StartAsync([.. ShippedModules.All]);
        var line = new BadLine { Only = "/restaurant.ListTables" };
        await using var owner = await Cashier.StartAsync(node.Node.Address, line: line);
        await FillInAsync(owner);
        line.Lost = 3;
        await owner.PressAsync(DeskKey.Enter);
        await owner.WriteDownKeyAsync();
        await owner.SeesAsync("== Tables ==");
        Assert.True(line.Count("/restaurant.ListTables") > 3);
    }

    [Fact]
    public async Task Two_people_set_up_the_same_computer_and_only_the_first_one_counts()
    {
        await using var node = await TestNode.StartAsync([.. ShippedModules.All]);
        await using var first = await Cashier.StartAsync(node.Node.Address);
        await using var second = await Cashier.StartAsync(node.Node.Address);
        await FillInAsync(first);
        await FillInAsync(second);
        await first.PressAsync(DeskKey.Enter);
        await first.WriteDownKeyAsync();
        await first.SeesAsync("Karachi Darbar · Nadia");
        await second.PressAsync(DeskKey.Enter);
        await second.SeesAsync("! This computer is already set up.");
        await second.SeesAsync("Device name");
        Assert.Equal(1, await CountSettingsAsync(node));
    }

    [Fact]
    public async Task Everything_can_be_read_in_Urdu()
    {
        await using var node = await TestNode.StartAsync([.. ShippedModules.All]);
        await using var owner = await Cashier.StartAsync(node.Node.Address);
        await owner.SeesAsync("Business profile, step 1 of 4");
        await owner.PressAsync(DeskKey.F12);
        await owner.SeesAsync("کاروبار کی تفصیل، مرحلہ 1 از 4");
        await owner.DoesNotSeeAsync("Branch name");
    }

    private static async Task FillInAsync(Cashier owner)
    {
        await FillInFirstStepAsync(owner, code: "gul2");
        await owner.SeesAsync("Taxes, step 2 of 4");
        await owner.PressAsync(DeskKey.Enter);
        await FillInOwnerAsync(owner, Pin);
        await owner.SeesAsync("Confirm PIN");
        await owner.TypeAsync(Pin);
    }

    private static async Task FillInFirstStepAsync(Cashier owner, string code)
    {
        await owner.SeesAsync("Business name");
        await owner.GoToAsync("Business name");
        await owner.TypeAsync(" Karachi Darbar ");
        await owner.GoToAsync("Address");
        await owner.TypeAsync("Main Boulevard");
        await owner.GoToAsync("Branch code");
        await owner.TypeAsync(code);
        await owner.PressAsync(DeskKey.Enter);
    }

    private static async Task FillInOwnerAsync(Cashier owner, string pin)
    {
        await owner.SeesAsync("Owner, step 3 of 4");
        await owner.GoToAsync("Owner name");
        await owner.TypeAsync("Nadia");
        await owner.GoToAsync("PIN");
        await owner.TypeAsync(pin);
        await owner.PressAsync(DeskKey.Enter);
    }

    private static async Task<SiteSettings> ReadSettingsAsync(TestNode node) =>
        JsonSerializer.Deserialize<SiteSettings>((await node.ReadTextAsync("SELECT settings_json FROM site_settings"))!, EngineJson.Options)!;

    private static async Task<int> CountSettingsAsync(TestNode node) =>
        int.Parse((await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM site_settings"))!, CultureInfo.InvariantCulture);
}
