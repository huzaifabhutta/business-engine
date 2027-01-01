using Engine.Contracts.Cash;
using Engine.Contracts.Devices;
using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>Each application has its own address and pages, and works without the others.</summary>
[Trait("Speed", "Slow")]
public sealed class ApplicationTests(Browser browser)
{
    [Fact]
    public async Task Each_application_opens_at_its_address_and_loads_only_its_own_pages()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var counter = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, station: "2");
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        foreach (var (device, address, folder) in new[]
        {
            (counter, "/pos", "pos"), (tablet, "/waiter", "staff"), (counter, "/kitchen", "display"), (counter, "/office", "office"),
        })
        {
            var files = new HashSet<string>(StringComparer.Ordinal);
            void Remember(object? sender, IRequest request) => files.Add(new Uri(request.Url).AbsolutePath);
            await device.Page.GotoAsync("about:blank");
            device.Page.Request += Remember;
            await device.Page.GotoAsync($"{node.Node.Node.Address.GetLeftPart(UriPartial.Authority)}{address}");
            await Assertions.Expect(device.Page.Locator(address == "/pos" || address == "/waiter" ? "[data-table='1']" : ".page")).ToBeVisibleAsync();
            await Assertions.Expect(device.Page.Locator("header .business, .kitchen-top")).ToBeAttachedAsync();
            device.Page.Request -= Remember;

            var pages = files.Where(f => f.StartsWith("/screens/", StringComparison.Ordinal) && !f.EndsWith(".json", StringComparison.Ordinal)).ToArray();
            Assert.Contains($"/screens/apps/{folder}/main.js", pages);
            Assert.All(pages, f => Assert.Matches($"^/screens/(shared/|react/|businesses/restaurant/|apps/{folder}/)", f));
        }
    }

    [Theory]
    [InlineData("pos")]
    [InlineData("staff")]
    [InlineData("display")]
    [InlineData("office")]
    public async Task An_application_does_its_main_task_while_the_others_are_not_there(string name)
    {
        await using var node = await RestaurantNode.OpenAsync(browser, change: o => o with { Applications = [new ScreenApplication(name)] });
        await node.OpenKitchensAsync();
        var tablet = name switch
        {
            "display" => await node.AddUnknownAsync(),
            "office" => await node.AddAsync("Ayesha", RestaurantNode.OwnerPin),
            _ => await node.AddAsync("Sana", RestaurantNode.StaffPin, station: name == "pos" ? "2" : null),
        };
        switch (name)
        {
            case "pos" or "staff":
                await tablet.PressTableAsync("4");
                await tablet.PressExactlyAsync("Tandoor");
                await tablet.PressAsync("Naan Rs 40");
                await tablet.PressAsync("Send order");
                await tablet.PressExactlyAsync("Back");
                await tablet.TableSaysAsync("4", "Rs 40");
                break;
            case "display":
                await node.ConnectDisplayAsync(tablet);
                await tablet.SeesAsync("All stations");
                break;
            default:
                await tablet.GoToAsync("Menu");
                await tablet.SeesAsync("Naan");
                break;
        }

        foreach (var other in ScreenApplication.OfSite.Where(a => a.Name != name))
        {
            var answer = await tablet.Page.APIRequest.GetAsync($"{node.Node.Node.Address}{other.Name}");
            Assert.Equal(404, answer.Status);
        }
    }

    [Fact]
    public async Task Every_old_address_leads_to_the_page_it_named()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var counter = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, station: "2");
        foreach (var (page, address) in new[]
        {
            ("tables", "/pos"), ("others", "/pos"), ("bills", "/pos"), ("cash", "/pos"), ("kitchen", "/kitchen"), ("dashboard", "/office"), ("reports", "/office"), ("findings", "/office"),
            ("menu", "/office"), ("plan", "/office"), ("codes", "/office"), ("profile", "/office"), ("staff", "/office"), ("settings", "/office"), ("tax", "/office"),
        })
        {
            await counter.Page.GotoAsync("about:blank");
            await counter.Page.GotoAsync($"{node.Node.Node.Address}#/{page}");
            await Assertions.Expect(counter.Page.Locator($".page-{page}")).ToBeVisibleAsync();
            Assert.Equal($"{address}#/{page}", new Uri(counter.Page.Url).PathAndQuery + new Uri(counter.Page.Url).Fragment);
        }
    }

    [Fact]
    public async Task The_first_address_leads_each_person_to_the_application_for_them_and_later_to_the_last_one()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await tablet.Page.WaitForURLAsync("**/waiter");
        await tablet.Page.GotoAsync("/office");
        await tablet.Page.WaitForURLAsync("**/waiter");
        var counter = await node.AddAsync("Hamza", RestaurantNode.StaffPin, station: "2");
        await counter.Page.WaitForURLAsync("**/pos");
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await owner.Page.WaitForURLAsync("**/office");
        await owner.PressExactlyAsync("Apps");
        await Assertions.Expect(owner.Page.Locator("dialog a")).ToHaveTextAsync(["Waiter", "Kitchen display", "Back Office"]);
        await Readable.CheckAsync(owner, "applications");
        await owner.PictureAsync("applications");
        await owner.Page.Keyboard.PressAsync("Escape");
        await owner.PressExactlyAsync("اردو");
        await owner.PressExactlyAsync("ایپس");
        await Readable.CheckAsync(owner, "applications in Urdu");
        await owner.PictureAsync("applications-ur");
        await owner.Page.Keyboard.PressAsync("Escape");
        await owner.PressExactlyAsync("English");
        await owner.GoToAsync("Tables");
        await owner.Page.GotoAsync("/");
        await owner.Page.WaitForURLAsync("**/waiter");
    }

    [Fact]
    public async Task A_display_opens_without_a_name_and_goes_on_after_the_browser_and_the_main_computer_were_started_again()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        var display = await node.AddUnknownAsync();
        await display.FillAsync("Device name", "Kitchen display");
        await display.PressAsync("Request approval");
        await display.SeesAsync("Waiting for approval");
        await manager.GoToAsync("Settings");
        await manager.PressExactlyAsync("Approve");
        await manager.Page.Locator("dialog select").SelectOptionAsync("Display");
        await Assertions.Expect(manager.Page.Locator("dialog input[name=station]")).ToHaveCountAsync(0);
        await Readable.CheckAsync(manager, "approving a display");
        await manager.PictureAsync("display-approve");
        await manager.Page.Locator("dialog button.main").ClickAsync();
        await display.Page.WaitForURLAsync("**/kitchen");
        await display.SeesAsync("All stations");
        await Readable.CheckBothAsync(display, "display");
        await display.SeesAsync("No open tickets.");
        await display.PictureAsync("display-1280");
        await Assertions.Expect(display.Page.Locator(".leave, .applications, header")).ToHaveCountAsync(0);

        // No other address opens anything else there.
        await display.Page.GotoAsync("/office");
        await display.Page.WaitForURLAsync("**/kitchen");
        await display.Page.ReloadAsync();
        await display.SeesAsync("All stations");
        await node.Node.RestartAsync(null, new Modules.Restaurant.RestaurantModule());
        await Assertions.Expect(display.Page.Locator(".offline")).ToBeHiddenAsync(new() { Timeout = 15_000 });

        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await waiter.PressTableAsync("4");
        await waiter.PressExactlyAsync("Tandoor");
        await waiter.PressAsync("Naan Rs 40");
        await waiter.PressAsync("Send order");
        await waiter.SeesAsync("Order sent to the kitchen");

        // A request that got lost while the computer stopped is given up after six seconds.
        await Assertions.Expect(display.Page.GetByText("Naan").First).ToBeVisibleAsync(new() { Timeout = 12_000 });
        Assert.Contains(await node.Node.Counter.AskAsync(new ListDevices()), d => d is { Use: DeviceUse.Display, State: DeviceState.Approved });
    }

    [Fact]
    public async Task A_kitchen_display_works_past_midnight_and_the_end_of_the_day_while_people_have_to_sign_in_again()
    {
        var time = new ManualTime(new DateTimeOffset(2026, 12, 29, 17, 0, 0, TimeSpan.FromHours(5)));
        await using var node = await RestaurantNode.OpenAsync(browser, change: o => o with { Time = time });
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        var display = await node.AddUnknownAsync();
        await node.ConnectDisplayAsync(display);

        await CookAsync("1");
        time.Now = time.Now.AddHours(6.9);
        await CookAsync("2");
        time.Now = time.Now.AddMinutes(20);
        await CookAsync("3");

        // The owner closes the evening while the kitchen is empty.
        time.Now = new DateTimeOffset(2026, 12, 30, 6, 0, 0, TimeSpan.FromHours(5));
        var open = await node.Node.Counter.AskAsync(new ReadOpenDay());
        await node.Node.Counter.SendAsync(new CloseDay(open.BusinessDate, [.. open.Holders.Select(h => new CashCount(h.HolderId, 0))]));

        // A person has to sign in again in the morning, and nobody has to touch the display.
        time.Now = time.Now.AddHours(5);
        await waiter.Page.ReloadAsync();
        await waiter.SeesAsync("Select your account");
        await waiter.SignInAsync("Sana", RestaurantNode.StaffPin);
        await CookAsync("5");
        Assert.EndsWith("/kitchen", display.Page.Url, StringComparison.Ordinal);

        async Task CookAsync(string table)
        {
            await waiter.PressTableAsync(table);
            await waiter.PressExactlyAsync("Tandoor");
            await waiter.PressAsync("Roghni Naan");
            await waiter.PressAsync("Send order");
            await waiter.SeesAsync("Order sent to the kitchen");
            await waiter.PressExactlyAsync("Back");
            var ticket = display.Page.Locator(".board-cooking .job", new() { HasText = $"Table {table}" });
            await Assertions.Expect(ticket).ToHaveCountAsync(1);
            await ticket.Locator(".main").ClickAsync();
            await Assertions.Expect(ticket).ToHaveCountAsync(0);
        }
    }
}
