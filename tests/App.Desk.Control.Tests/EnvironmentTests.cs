using App.Desk.Parts;
using App.Desk.Start;
using App.Desk.Tests;
using App.Site;
using App.Site.Practice;
using App.Site.Tests;
using App.Site.Tests.Taxes;
using Engine.Contracts.Cash;
using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Contracts.Tax;

namespace App.Desk.Control.Tests;

/// <summary>The switch between real sales and the sandbox in the Windows app.</summary>
public sealed class EnvironmentTests
{
    private const string Notice = "Sandbox. Sales here are not real.";

    [Fact]
    public async Task Before_a_site_is_live_every_screen_says_that_sales_are_not_real_and_the_switch_leads_to_going_live()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await Cashier.OpenNodeAsync(service.Address);
        await using var manager = await SignInAsync(node, "Hamza");
        await manager.SeesAsync(Notice);
        await manager.PressInVainAsync(DeskKey.ControlT);
        await manager.PressAsync(DeskKey.F10, DeskKey.ControlH);
        await manager.SeesAsync("All sales of this branch are tests at present.");
        await manager.SeesAsync(Notice);
        await manager.ClickAsync("Environment", "Sandbox");
        await manager.SeesAsync("Sandbox");
        await manager.PressAsync(DeskKey.F12);
        await manager.SeesAsync("سینڈ باکس۔ یہاں کی فروخت اصلی نہیں۔");
    }

    [Fact]
    public async Task A_manager_turns_it_on_and_is_in_it_at_once_and_a_cashier_changes_to_it_and_back_with_one_switch()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await OpenLiveAsync(service);
        await using var app = await SignInAsync(node, "Hamza");
        await app.DoesNotSeeAsync(Notice);
        await app.PressInVainAsync(DeskKey.ControlT);
        await app.PressAsync(DeskKey.F10, DeskKey.ControlH);
        await app.SeesAsync("Practise with the present items, staff and devices while others sell.");
        await app.ClickAsync("Environment", "Sandbox");
        await app.SeesAsync(Notice);
        await app.SeesAsync("== Select your account ==");

        // Nobody has to approve this computer again.
        await app.SignInAsync("Sana", Cashier.StaffPin);
        await app.SeesAsync(Notice);
        await app.DoesNotSeeAsync("ControlT");
        await app.PressAsync(DeskKey.F11);
        await app.SeesAsync("ControlT Live");
        await app.PressAsync(DeskKey.ControlT);
        await app.DoesNotSeeAsync(Notice);
        await app.SeesAsync("== Select your account ==");
        await app.SeesAsync("ControlT Sandbox");
        await app.PressAsync(DeskKey.ControlT);
        await app.SeesAsync(Notice);
        await app.PressAsync(DeskKey.ControlT);
        await app.SeesAsync("ControlT Sandbox");

        // While real sales are made, there is no switch that somebody could touch by mistake.
        await app.SignInAsync("Sana", Cashier.StaffPin);
        await app.DoesNotSeeAsync("ControlT");
    }

    [Fact]
    public async Task The_control_panel_is_always_that_of_the_real_system_and_turning_the_sandbox_off_leads_everyone_back()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await OpenLiveAsync(service);
        await using var app = await SignInAsync(node, "Hamza");
        await TurnOnAsync(node);
        await app.PressAsync(DeskKey.F11);
        await app.SeesAsync("ControlT Sandbox");
        await app.PressAsync(DeskKey.ControlT);
        await app.SignInAsync("Hamza", Cashier.StaffPin);
        await app.PressAsync(DeskKey.F10);
        await app.SeesAsync("Everything works");
        await app.DoesNotSeeAsync(Notice);
        await app.PressAsync(DeskKey.Escape);
        await app.SeesAsync("ControlT Sandbox");
        await app.PressAsync(DeskKey.ControlT);
        await app.SeesAsync(Notice);
        await node.Counter.SendAsync(new OpenTestDatabase(false));
        await app.DoesNotSeeAsync(Notice);
        await app.DoesNotSeeAsync("ControlT");

        await app.SignInAsync("Hamza", Cashier.StaffPin);
        await TurnOnAsync(node);
        await app.PressAsync(DeskKey.F10, DeskKey.ControlH);
        await app.SeesAsync("Each device can change between Live and Sandbox");
        await app.ClickAsync("Environment", "Sandbox");
        await app.SeesAsync("Practise with the present items, staff and devices while others sell.");
    }

    [Fact]
    public async Task A_manager_lets_the_sandbox_print_with_a_switch_that_is_off_at_first()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await OpenLiveAsync(service);
        await TurnOnAsync(node);
        await using var app = await SignInAsync(node, "Hamza");
        await app.PressAsync(DeskKey.F10, DeskKey.ControlH);
        await app.SeesAsync("Nothing is printed. Receipts are shown on the screen.");
        await app.ClickAsync("Environment", "Sandbox printing");
        await app.SeesAsync("Every printed order says TEST · DO NOT MAKE. The cash drawer stays closed.");
        Assert.True((await node.Counter.AskAsync(new ReadTestDatabase())).Prints);
        await app.ClickAsync("Environment", "Sandbox printing");
        await app.SeesAsync("Nothing is printed. Receipts are shown on the screen.");
    }

    /// <summary>With a notice, it goes before the sandbox closes. Without one, it finds nobody there any more.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    public async Task Someone_who_works_in_the_sandbox_is_back_at_real_sales_when_it_is_turned_off(int notice)
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await OpenLiveAsync(service, notice);
        await using var app = await SignInAsync(node, "Hamza");
        await TurnOnAsync(node);
        await app.PressAsync(DeskKey.F11);
        await app.SeesAsync("ControlT Sandbox");
        await app.PressAsync(DeskKey.ControlT);
        await app.SignInAsync("Sana", Cashier.StaffPin);
        await app.SeesAsync(Notice);
        await node.Counter.SendAsync(new OpenTestDatabase(false));
        await app.DoesNotSeeAsync(Notice);
        await app.SignInAsync("Sana", Cashier.StaffPin);
        await app.DoesNotSeeAsync(Notice);
    }

    private static Task<Cashier> SignInAsync(TestNode node, string person) =>
        Cashier.SignInAsync(node, person, change: options => options with { Control = new OwnSite(new SiteNodeOptions(node.Folder) { Address = $"{node.Node.Address}" }, new FakeService()) });

    private static async Task<TestNode> OpenLiveAsync(PunjabSimulator service, int notice = 0)
    {
        var node = await Cashier.OpenNodeAsync(service.Address);
        node.Change = options => options with { TestPort = _ => 0, SandboxTimes = options.SandboxTimes with { Notice = TimeSpan.FromSeconds(notice) } };
        await node.RestartAsync();
        var today = (await node.Counter.AskAsync(new ReadOpenDay())).BusinessDate;
        await node.Counter.SendAsync(new ChangeTaxRates(today, [new("standard", "Cash", 16), new("standard", "Digital", 8)], IsConfirmed: true));
        var before = node.Node;
        await node.Counter.SendAsync(new GoLive(new Dictionary<string, string> { ["1"] = "700001", ["2"] = "700002" }));
        for (var i = 0; ReferenceEquals(before, node.Node) && i < 500; i++) await Task.Delay(20, TestContext.Current.CancellationToken);
        await node.Counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
        return node;
    }

    private static async Task TurnOnAsync(TestNode node)
    {
        await node.Counter.SendAsync(new OpenTestDatabase(true));
        for (var i = 0; (await node.Counter.AskAsync(new ReadTestDatabase())).State != TestDatabaseState.Open; i++)
        {
            Assert.True(i < 500, node.ReadLogs());
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }
}
