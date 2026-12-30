using System.Collections.Concurrent;
using System.Diagnostics;
using App.Site.Tests.Taxes;
using Engine.Contracts.Sales;
using Engine.Contracts.Tax;
using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>What people see of the tax authority, which is simulated.</summary>
[Trait("Speed", "Slow")]
public sealed class TaxScreenTests(Browser browser)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_receipt_appears_with_its_tax_number_and_stays_marked_as_a_test()
    {
        await using var service = await PunjabSimulator.StartAsync();
        service.Delay = TimeSpan.FromSeconds(1);
        await using var node = await RestaurantNode.OpenAsync(browser, taxService: service.Address);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await StartPaymentAsync(counter);
        await counter.SeesAsync("Waiting for the tax number");

        // What to give back is there at once.
        await Assertions.Expect(counter.Page.Locator(".change")).ToContainTextAsync("Rs 412");
        await counter.PictureAsync("tax-1-waiting");
        await Assertions.Expect(PayScreenTests.Receipt(counter)).ToContainTextAsync("9000052011142444901");
        await Assertions.Expect(PayScreenTests.Receipt(counter)).ToContainTextAsync("TEST - NOT A VALID RECEIPT");
        await Assertions.Expect(PayScreenTests.Receipt(counter)).ToContainTextAsync("Tax invoice");
        await Assertions.Expect(PayScreenTests.Receipt(counter)).Not.ToContainTextAsync("DUPLICATE");
        await counter.PictureAsync("tax-2-receipt");
    }

    [Fact]
    public async Task Nobody_waits_longer_than_five_seconds_and_a_late_number_still_gets_onto_the_receipt()
    {
        await using var service = await PunjabSimulator.StartAsync();
        service.Delay = TimeSpan.FromSeconds(7);
        await using var node = await RestaurantNode.OpenAsync(browser, taxService: service.Address);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        var times = new ConcurrentDictionary<string, long>();
        counter.Page.Request += (_, request) => times.TryAdd(request.Url.Split('/')[^1], Stopwatch.GetTimestamp());
        var started = await StartPaymentAsync(counter);
        await Assertions.Expect(PayScreenTests.Receipt(counter)).ToContainTextAsync("Tax number not received yet");
        Assert.InRange(Stopwatch.GetElapsedTime(started), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(5));

        // On a slow computer, saving and drawing need the rest of the five seconds.
        Assert.InRange(Stopwatch.GetElapsedTime(times["ReadTaxResult"], times["IssueReceipt"]), TimeSpan.FromSeconds(3.5), TimeSpan.FromSeconds(4.4));

        await Assertions.Expect(PayScreenTests.Receipt(counter)).ToContainTextAsync("9000052011142444901", new() { Timeout = 10_000 });
        await Assertions.Expect(PayScreenTests.Receipt(counter)).Not.ToContainTextAsync("DUPLICATE");
    }

    [Fact]
    public async Task While_the_service_is_off_the_receipt_does_not_wait_for_it()
    {
        await using var service = await PunjabSimulator.StartAsync();
        service.IsWorking = false;
        await using var node = await RestaurantNode.OpenAsync(browser, taxService: service.Address);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        var started = await StartPaymentAsync(counter);
        await Assertions.Expect(PayScreenTests.Receipt(counter)).ToContainTextAsync("Tax number not received yet");
        Assert.InRange(Stopwatch.GetElapsedTime(started), TimeSpan.Zero, TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task Someone_who_leaves_while_waiting_gets_the_receipt_later_and_it_is_no_copy()
    {
        await using var service = await PunjabSimulator.StartAsync();
        service.Delay = TimeSpan.FromSeconds(2);
        await using var node = await RestaurantNode.OpenAsync(browser, taxService: service.Address);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await StartPaymentAsync(counter);
        await counter.SeesAsync("Waiting for the tax number");
        await counter.PressExactlyAsync("Done");
        await Assertions.Expect(counter.TableCard("4")).ToContainTextAsync("Free");
        await WaitAsync(node, 0, 0);
        await counter.GoToAsync("Orders");
        await counter.PressAsync("LHR-2-000001");
        await counter.PressAsync("Receipt");
        await Assertions.Expect(PayScreenTests.Receipt(counter)).ToContainTextAsync("9000052011142444901");
        await Assertions.Expect(PayScreenTests.Receipt(counter)).Not.ToContainTextAsync("DUPLICATE");
    }

    [Theory]
    [InlineData(820, 1180)]
    [InlineData(1440, 900)]
    public async Task A_manager_finds_every_bill_without_a_number_and_decides(int width, int height)
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await RestaurantNode.OpenAsync(browser, taxService: service.Address);
        service.Next = PunjabSimulator.Behaviour.HangUp;
        await SellAsync(node);
        await SellAsync(node);
        await WaitAsync(node, 2, 0);
        service.Next = PunjabSimulator.Behaviour.Refuse;
        await SellAsync(node);
        await WaitAsync(node, 3, 0);
        service.IsWorking = false;
        await SellAsync(node);
        await WaitAsync(node, 3, 1, TaxReasons.ServiceOff);

        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin, width, height);
        await manager.PressAsync("3 for review");
        await manager.SeesAsync("Sent, but no response was received.");
        await manager.SeesAsync("Response of the tax authority: Wrong POSID (401)");
        await manager.SeesAsync("The tax authority software on this computer does not respond.");
        await CheckWidthAsync(manager);
        await manager.PictureAsync($"tax-3-manager-{width}");
        await Readable.CheckAsync(manager, "tax invoices");

        // Another one is paid while the page is open.
        await Assertions.Expect(Row(manager, 5)).ToHaveCountAsync(0);
        await SellAsync(node);
        await Assertions.Expect(Row(manager, 5)).ToBeVisibleAsync();

        // The first one was found there.
        await Row(manager, 1).GetByRole(AriaRole.Button, new() { Name = "Enter number" }).ClickAsync();
        await manager.FillAsync("Tax authority number", "12345");
        await manager.PressExactlyAsync("Save");
        await manager.SeesAsync("This is not a tax authority number.");
        await manager.FillAsync("Tax authority number", "126983DJCN820607");
        await manager.PictureAsync($"tax-4-enter-{width}");
        await manager.PressExactlyAsync("Save");
        await manager.SeesAsync("Number saved.");
        await Assertions.Expect(Row(manager, 1)).ToHaveCountAsync(0);

        // The second one was not.
        (service.Next, service.IsWorking) = (PunjabSimulator.Behaviour.Accept, true);
        await Row(manager, 2).GetByRole(AriaRole.Button, new() { Name = "Send again" }).ClickAsync();
        await manager.SeesAsync("Check there first.");
        await manager.PictureAsync($"tax-5-again-{width}");
        await manager.PressAsync("Not found there. Send again");
        await Assertions.Expect(Row(manager, 2)).ToHaveCountAsync(0);

        await Row(manager, 3).GetByRole(AriaRole.Button, new() { Name = "Send again" }).ClickAsync();
        await manager.Page.Locator("dialog").GetByRole(AriaRole.Button, new() { Name = "Send again", Exact = true }).ClickAsync();
        await manager.SeesAsync("No invoices require review.");
        await manager.SeesAsync("No pending invoices.");
        await Assertions.Expect(manager.Page.Locator("header").GetByText("Tax ✓")).ToBeVisibleAsync();
    }

    [Theory]
    [InlineData(820, 1180)]
    [InlineData(1440, 900)]
    public async Task The_page_about_tax_numbers_is_also_in_urdu(int width, int height)
    {
        await using var service = await PunjabSimulator.StartAsync();
        service.Next = PunjabSimulator.Behaviour.HangUp;
        await using var node = await RestaurantNode.OpenAsync(browser, taxService: service.Address);
        await SellAsync(node);
        await WaitAsync(node, 1, 0);
        service.IsWorking = false;
        await SellAsync(node);
        await WaitAsync(node, 1, 1, TaxReasons.ServiceOff);
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin, width, height);
        await manager.PressExactlyAsync("اردو");
        await manager.PressAsync("1 جائزے کے لیے");
        await manager.SeesAsync("بھیج دی گئی، لیکن جواب موصول نہیں ہوا۔");
        await manager.SeesAsync("اس کمپیوٹر پر ٹیکس ادارے کا سافٹ ویئر جواب نہیں دے رہا۔");
        await CheckWidthAsync(manager);
        await manager.PictureAsync($"tax-6-urdu-{width}");
        await Readable.CheckAsync(manager, "tax invoices in Urdu");
        await manager.PressAsync("دوبارہ بھیجیں");
        await manager.SeesAsync("دو بار بھیجنے پر ٹیکس دو بار ادا کرنا ہو گا۔");
        await manager.PictureAsync($"tax-7-urdu-again-{width}");
    }

    [Fact]
    public async Task An_operator_and_a_business_that_sends_nothing_see_nothing_about_it()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var connected = await RestaurantNode.OpenAsync(browser, isFilled: false, taxService: service.Address);
        var waiter = await connected.AddAsync("Sana", RestaurantNode.StaffPin);
        await using var other = await RestaurantNode.OpenAsync(browser, isFilled: false);
        var manager = await other.AddAsync("Hamza", RestaurantNode.StaffPin);
        await manager.Page.RunAndWaitForResponseAsync(() => manager.Page.ReloadAsync(), "**/ReadTaxBacklog");
        foreach (var tablet in new[] { waiter, manager })
        {
            await Assertions.Expect(tablet.Page.Locator("header nav")).ToBeVisibleAsync();
            await Assertions.Expect(tablet.Page.Locator("header").GetByText("Tax")).ToBeHiddenAsync();
        }

        await waiter.Page.EvaluateAsync("() => { location.hash = '#/tax'; }");
        await Assertions.Expect(waiter.Page.GetByText("Unconfirmed tax invoices")).ToHaveCountAsync(0);
    }

    private static ILocator Row(Tablet tablet, int number) => tablet.Page.Locator(".row", new() { HasText = $"LHR-1-00000{number}" });

    /// <summary>Orders, and takes the money in cash.</summary>
    /// <returns>When the last button was pressed.</returns>
    private static async Task<long> StartPaymentAsync(Tablet counter)
    {
        await PayScreenTests.OrderAsync(counter, "4", "Chicken Karahi", "Full");
        await counter.PressExactlyAsync("Pay");
        await PayScreenTests.Totals(counter).First.ClickAsync();
        await counter.PressExactlyAsync("Rs 2,500");
        var pressed = Stopwatch.GetTimestamp();
        await counter.PressAsync("Charge Rs 2,088");
        return pressed;
    }

    private static async Task SellAsync(RestaurantNode node)
    {
        var tea = node.Node.Tea;
        var line = new SaleLine(Guid.NewGuid(), tea.ItemId, null, null, "Tea", 1, tea.Price.Amount, 0, tea.TaxCategory);
        await node.Node.Counter.SendAsync(new CompleteSale(new SaleDraft(Guid.NewGuid(), null, [line], 0, [new Payment(PaymentMethod.Cash, 116, null)])));
    }

    /// <summary>Waits until so many bills need a decision and so many wait to be sent, the first of these for this reason.</summary>
    private static async Task WaitAsync(RestaurantNode node, int undecided, int waiting, string? reason = null)
    {
        for (var i = 0; ; i++)
        {
            var backlog = await node.Node.Counter.AskAsync(new ReadTaxBacklog());
            var (open, others) = (backlog.Invoices.Where(b => b.Status != TaxStatus.Pending), backlog.Invoices.Where(b => b.Status == TaxStatus.Pending).ToArray());
            if (open.Count() == undecided && others.Length == waiting && (reason is null || others[0].Reason == reason)) return;
            Assert.True(i < 500, $"It is still {string.Join(", ", backlog.Invoices)}.");
            await Task.Delay(20, Cancel);
        }
    }

    private static async Task CheckWidthAsync(Tablet tablet) => Assert.False(
        await tablet.Page.EvaluateAsync<bool>("() => [document.documentElement, ...document.querySelectorAll('.page')].some(e => e.scrollWidth > e.clientWidth)"),
        "The page is wider than the device.");
}
