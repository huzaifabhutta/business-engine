using System.Text.RegularExpressions;
using App.Shipped;
using Architecture.Tests;
using Engine.Contracts.Cash;
using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Runtime.Modules;
using Microsoft.Playwright;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;

namespace App.Screens.Tests;

/// <summary>What an owner reads in the activity log.</summary>
public sealed partial class ActivityScreenTests(Browser browser)
{
    [Theory]
    [InlineData(1280, 800)]
    [InlineData(390, 844)]
    [Trait("Speed", "Slow")]
    public async Task An_owner_finds_who_removed_an_item_gave_a_discount_and_changed_a_price(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = node.Node.Counter;
        var dish = (await counter.AskAsync(new ReadMenu())).Dishes.First(d => d.Sizes.Count == 2);
        var item = (await counter.AskAsync(new ListItems())).Single(i => i.ItemId == dish.ItemId);
        var table = (await counter.AskAsync(new ListTables())).Tables.Single(t => t.Name == "4");

        SaleLine Line(int size) => new(Guid.NewGuid(), dish.ItemId, dish.Sizes[size].SizeId, null, item.Name, 2, dish.Sizes[size].Price, 0, item.TaxCategory);
        var (kept, gone) = (Line(0), Line(1));
        var order = new OrderDraft(
            Guid.NewGuid(), Channels.DineIn, [kept, gone], new Fulfilment(FulfilmentMethod.Immediate, null, null, null), [],
            new Dictionary<string, string> { [OrderAttributes.Table] = $"{table.TableId}", [OrderAttributes.Waiter] = $"{counter.User}" });
        await counter.SendAsync(new PlaceOrder(order));
        await counter.SendAsync(new ChangeOrder(order with { Lines = [kept] }, 1) { Reason = "Ordered by mistake" });
        var total = (await counter.AskAsync(new PriceSale([kept], 50))).Cash.Total;
        await counter.SendAsync(new CompleteSale(new SaleDraft(Guid.NewGuid(), order.OrderId, [kept], 50, [new Payment(PaymentMethod.Cash, total, null)])));
        await counter.SendAsync(new SaveDish(dish with { Sizes = [dish.Sizes[0] with { Price = dish.Sizes[0].Price + 25 }, dish.Sizes[1]] }));

        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, width, height);
        await owner.GoToAsync("Activity log");
        await SeesAsync("Order items removed", "Table 4", $"{item.Name} · Quantity: 2 (removed)", "Reason: Ordered by mistake");
        await SeesAsync("Discount applied", "Table 4", "Amount: Rs 50");
        var price = dish.Sizes[0].Price;
        await SeesAsync("Menu item updated", item.Name, $"Price: Rs {price:#,0} → Rs {price + 25:#,0}");
        await Assertions.Expect(Rows().Filter(new() { HasText = "Menu item updated" }).First).Not.ToContainTextAsync("1,800");
        await owner.PictureAsync($"activity-{width}");
        await Readable.CheckBothAsync(owner, "activity log");
        Assert.True(await owner.Page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"));

        // The groups leave only what was asked for.
        await owner.Page.GetByLabel("Action").SelectOptionAsync("Refunds and voids");
        await Assertions.Expect(Rows()).ToHaveCountAsync(1);
        await Assertions.Expect(Rows()).ToContainTextAsync("Order items removed");
        await owner.Page.GetByLabel("Employee").SelectOptionAsync("Sana");
        await owner.SeesAsync("No activity matches these filters.");

        async Task SeesAsync(string action, params string[] details)
        {
            var row = Rows().Filter(new() { Has = owner.Page.GetByRole(AriaRole.Rowheader, new() { Name = action, Exact = true }) }).First;
            foreach (var detail in details) await Assertions.Expect(row).ToContainTextAsync(detail);
        }

        ILocator Rows() => owner.Page.Locator(".activity tbody tr");
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public async Task Older_entries_come_on_request_and_all_of_them_stand_in_the_file()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        for (var i = 1; i <= 110; i++) await node.Node.Counter.SendAsync(new OpenDrawer($"Change number {i}"));
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        await manager.GoToAsync("Activity log");
        await manager.Page.GetByLabel("Action").SelectOptionAsync("Cash and settlements");
        var rows = manager.Page.Locator(".activity tbody tr");
        foreach (var count in new[] { 50, 100, 110 })
        {
            await Assertions.Expect(rows).ToHaveCountAsync(count);
            if (count < 110) await manager.PressAsync("Show older entries");
        }

        await Assertions.Expect(rows.First).ToContainTextAsync("Change number 110");
        await Assertions.Expect(rows.Last).ToContainTextAsync("Change number 1");
        await Assertions.Expect(manager.Page.GetByRole(AriaRole.Button, new() { Name = "Show older entries" })).ToHaveCountAsync(0);

        var file = await ReportFileTests.ExportAsync(manager);
        Assert.StartsWith("Sandbox Activity log ", file.Name, StringComparison.Ordinal);
        Assert.Equal(["Time", "Employee", "Action", "Subject", "Details"], file.Rows[0].Select(c => c.Text));
        Assert.Equal(111, file.Rows.Length);
        Assert.Equal("Reason: Change number 110", file.Rows[1][4].Text);
    }

    /// <summary>Otherwise people would read engine names, or never find an entry.</summary>
    [Fact]
    public void Every_action_that_the_program_writes_down_has_words_and_a_group()
    {
        var root = Repository.Root;
        var written = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains("/obj/", StringComparison.Ordinal)).Select(f => File.ReadAllText(f)).Where(t => WritesDown().IsMatch(t))
            .SelectMany(t => EngineName().Matches(OtherNames().Replace(t, string.Empty)).Select(m => m.Groups[1].Value))
            .Concat(["settlement.matched"]).ToHashSet();
        Assert.Superset(new HashSet<string> { "sale.returned", "order.reduced", "discount.given", "staff.pin-changed", "tax.connection-saved", "printers.saved" }, written);

        var modules = new ModuleHost(ShippedModules.All).CommandActions.Where(a => a.StartsWith("restaurant.", StringComparison.Ordinal) || a.StartsWith("selfordering.", StringComparison.Ordinal)).ToArray();
        Assert.Contains("restaurant.save-dish", modules);
        Assert.All(written.Concat(modules), action => Assert.True(PageFiles.Words.Contains($"action.{action}"), $"\"{action}\" has no words."));

        // What the program does by itself is not what people look for.
        string[] byItself = ["device.asked-again", "device.requested", "job.marked", "job.queued", "requests.received", "settings.received", "tax.request", "tax.result"];
        var grouped = File.ReadAllText(Path.Combine(root, "src/Shared/App.Screens/Web/src/activity/actions.ts")) + PageFiles.ReadText(PageFiles.Restaurant.Folder + "office.js");
        Assert.Equal(byItself, written.Concat(modules).Where(a => !grouped.Contains($"\"{a}\"", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
    }

    [GeneratedRegex(@"Audit(Async|\.AddAsync)\(|SettingsChange\.|StaffChange\.|TaxConnectionChange\.|SettlementRecorder|TaxDecision")]
    private static partial Regex WritesDown();

    /// <summary>Refusals, events and comments.</summary>
    [GeneratedRegex(@"Refused(Exception)?\(\s*""[^""]*""|=> new\(""[^""]*""|///.*|(Events\.AddAsync|NewEvent|OrderRecorder\.SaveAsync)\([^;]*?""[^""]*""")]
    private static partial Regex OtherNames();

    [GeneratedRegex(@"""([a-z]+\.[a-z]+(?:-[a-z]+)*)""")]
    private static partial Regex EngineName();
}
