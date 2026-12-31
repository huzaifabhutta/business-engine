using App.Desk.Parts;
using App.Site.Tests;
using Engine.Contracts.Calls;
using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Runtime.Requests;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;
using Modules.SelfOrdering;

namespace App.Desk.Tests;

/// <summary>Guests order on their own phone, and the person at the main computer answers with the keyboard.</summary>
public sealed class GuestTests
{
    [Fact]
    public async Task Waiting_orders_and_calls_are_seen_on_every_screen_and_answered_with_the_keyboard()
    {
        await using var node = await Cashier.OpenRestaurantAsync();

        // The news come at once, and not only when the app looks again by itself.
        await using var cashier = await Cashier.SignInAsync(node, "Hamza", station: "2", change: o => o with { Times = o.Times with { Care = TimeSpan.FromHours(1) } });
        await cashier.PressInVainAsync(DeskKey.ControlG);
        var (order, call) = (await RequestAsync(node, "1", 3, "کم گھی"), await CallAsync(node, "2", CallTopics.Bill));
        await ReceiveAsync(node, [order]);
        await cashier.SeesAsync("[ControlG Guest orders: 1]");
        await ReceiveAsync(node, [order], call);
        foreach (var screen in new[] { DeskKey.F2, DeskKey.F3, DeskKey.F4, DeskKey.ControlR, DeskKey.F1 })
        {
            await cashier.PressForNewScreenAsync(screen);
            await cashier.SeesAsync("[ControlG Guest orders: 1 · Service calls: 1]");
        }

        // From the middle of another order, which stays as it is.
        await cashier.OpenTableAsync("5");
        await cashier.AddAsync("roghni");
        await cashier.PressAsync(DeskKey.ControlG);
        await cashier.SeesAsync("== Guest requests ==");
        await cashier.SeesAsync("* Table 2 · 0 min · Bill requested");
        await cashier.SeesAsync("- Table 1 · 3 × Naan · 0 min · Rs 120");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Table 2 ==");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("[ControlG Guest orders: 1]");
        Assert.Empty(await node.Counter.AskAsync(new ListCalls()));

        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Table 1 ==");
        await cashier.SeesAsync("3 · Naan · کم گھی · Rs 120");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.DoesNotSeeAsync("Guest orders");
        Assert.True(Assert.Single(await node.Counter.AskAsync(new ListRequests())).IsAccepted);
        Assert.Null(await cashier.LookAsync(d => d.Dialog));
        await cashier.SeesAsync("== Table 5 ==");
        await cashier.SeesAsync("Roghni Naan");

        // The cloud confirms it, and the table shows who ordered.
        await ReceiveAsync(node, [order with { IsAccepted = true }]);
        await cashier.PressAsync(DeskKey.F1);
        await cashier.SeesAsync("Guest order · 0 min");
    }

    [Fact]
    public async Task A_refusal_needs_a_reason_and_the_only_one_who_waits_is_opened_at_once()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        var order = await RequestAsync(node, "1", 1);
        await ReceiveAsync(node, [order]);
        await cashier.SeesAsync("[ControlG Guest orders: 1]");
        await cashier.PressAsync(DeskKey.ControlG);
        await cashier.SeesAsync("== Table 1 ==");
        await cashier.PressAsync(DeskKey.F8);
        await cashier.SeesAsync("(Enter Decline)");
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.TypeAsync("The kitchen is closed");
        await ReceiveAsync(node, [order], await CallAsync(node, "2", CallTopics.Staff));
        await cashier.SeesAsync("Service calls: 1");
        await cashier.SeesAsync("[The kitchen is closed]");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("[ControlG Service calls: 1]");
        Assert.Null(await cashier.LookAsync(d => d.Dialog));
        Assert.False(Assert.Single(await node.Counter.AskAsync(new ListRequests())).IsAccepted);
        Assert.Equal("The kitchen is closed", await node.ReadTextAsync("SELECT reason FROM waiting_requests"));
    }

    [Fact]
    public async Task Whoever_answers_too_late_is_told_and_nothing_else_is_answered_by_mistake()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        var clock = new Clock();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", change: o => o with { Time = clock });
        var (first, second) = (await RequestAsync(node, "1", 1), await RequestAsync(node, "2", 2));
        await ReceiveAsync(node, [first, second]);
        await cashier.SeesAsync("Guest orders: 2");
        await cashier.PressAsync(DeskKey.ControlG);
        await cashier.ChooseAsync("Table 1");

        // A call comes in above it. What was chosen stays chosen.
        await ReceiveAsync(node, [first, second], await CallAsync(node, "3", CallTopics.Staff));
        await cashier.SeesAsync("- Table 3 · 0 min · Waiter requested");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Table 1 ==");
        await ReceiveAsync(node, [first, second]);
        await node.Counter.SendAsync(new AnswerRequest(first.Content.OrderId, true, null));
        await cashier.SeesAsync("[ControlG Guest orders: 1]");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("! This order was already answered.");
        await cashier.SeesAsync("== Guest requests ==");
        Assert.Null((await node.Counter.AskAsync(new ListRequests())).Single(r => r.Content.OrderId == second.Content.OrderId).IsAccepted);

        // How long somebody waits goes on. One that the cloud ended leaves the screen.
        clock.Ahead = TimeSpan.FromMinutes(3);
        await cashier.SeesAsync("2 × Naan · 3 min");
        await ReceiveAsync(node, [first]);
        await cashier.SeesAsync("No open requests.");
        await cashier.DoesNotSeeAsync("ControlG");
    }

    [Fact]
    public async Task A_table_that_is_paused_is_shown_and_its_orders_are_allowed_again()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await ReceiveAsync(node, [], await CallAsync(node, "1", CallTopics.Paused));
        await cashier.SeesAsync("[ControlG Service calls: 1]");
        await cashier.PressAsync(DeskKey.ControlG);
        await cashier.SeesAsync("Too many orders were waiting.");
        await cashier.SeesAsync("Allow orders");
        await cashier.DoesNotSeeAsync("Accept call");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.DoesNotSeeAsync("ControlG");
        Assert.Empty(await node.Counter.AskAsync(new ListCalls()));
    }

    [Fact]
    public async Task Guests_who_wait_are_shown_in_urdu_and_to_nobody_who_has_not_signed_in()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await ReceiveAsync(node, [await RequestAsync(node, "1", 1)]);
        await cashier.SeesAsync("Guest orders: 1");
        await cashier.PressAsync(DeskKey.F12);
        await cashier.SeesAsync("[ControlG مہمانوں کے آرڈر: 1]");
        await cashier.PressAsync(DeskKey.F11);
        await cashier.DoesNotSeeAsync("ControlG");
        await cashier.PressInVainAsync(DeskKey.ControlG);
    }

    private static Task<int> ReceiveAsync(TestNode node, IReadOnlyList<ListedRequest> requests, params CustomerCall[] calls) => node.SendInsideAsync(new ReceiveRequests(requests) { Calls = calls });

    private static async Task<ListedRequest> RequestAsync(TestNode node, string table, int quantity, string? note = null)
    {
        var naan = (await node.Counter.AskAsync(new ListItems())).Single(i => i.Name == "Naan");
        var size = (await node.Counter.AskAsync(new Modules.Restaurant.Menu.ReadMenu())).Dishes.Single(d => d.ItemId == naan.ItemId).Sizes[0].SizeId;
        var line = new SaleLine(Guid.NewGuid(), naan.ItemId, size, null, naan.Name, quantity, 40, 0, naan.TaxCategory)
        {
            Attributes = note is null ? null : new Dictionary<string, string> { [LineAttributes.Note] = note },
        };
        var content = new OrderDraft(Guid.NewGuid(), Channels.DineIn, [line], new Fulfilment(FulfilmentMethod.Immediate, null, null, null), [], await PlaceAsync(node, table));
        return new ListedRequest(content, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(10), false);
    }

    private static async Task<CustomerCall> CallAsync(TestNode node, string table, string topic) =>
        new(Guid.NewGuid(), topic, $"Table {table}", await PlaceAsync(node, table), DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(10));

    private static async Task<Dictionary<string, string>> PlaceAsync(TestNode node, string table) =>
        new() { [OrderAttributes.Table] = $"{(await node.Counter.AskAsync(new ListTables())).Tables.Single(t => t.Name == table).TableId}" };

    /// <summary>The clock on the wall, which a test can put forward.</summary>
    private sealed class Clock : TimeProvider
    {
        public TimeSpan Ahead { get; set; }

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Ahead;
    }
}
