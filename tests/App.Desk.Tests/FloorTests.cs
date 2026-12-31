using System.Diagnostics;
using App.Desk.Parts;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Tables;
using Screens.Restaurant;

namespace App.Desk.Tests;

/// <summary>The tables where they stand in their rooms.</summary>
public sealed class FloorTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 1, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Every_table_stands_where_somebody_put_it_and_a_change_is_seen_at_once()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        var plan = await node.Counter.AskAsync(new ListTables());
        var hall = plan.Areas[0];
        var tables = plan.Tables.Where(t => t.AreaId == hall.AreaId).ToArray();
        var one = tables.Single(t => t.Name == "1");
        Assert.Equal(["Hall", "Roof"], await cashier.LookAsync(d => ListOf(d).Pages.Select(p => p.Name).ToArray()));
        Assert.Equal(Spot(one.Place!.X, one.Place.Y, 96, 76), Bare(await SpotAsync(cashier, "1")));

        // Somebody moves the table to the other side of the room, makes it round, and draws the kitchen.
        Table[] others = [.. tables.Where(t => t.TableId != one.TableId)];
        var kitchen = new RoomPart(Guid.NewGuid(), hall.AreaId, RoomPartKind.Kitchen, 836, 440, 100, 120);
        var door = new RoomPart(Guid.NewGuid(), hall.AreaId, RoomPartKind.Door, 16, 480, 62, 62);
        await node.Counter.SendAsync(new ArrangeArea(hall.AreaId, [.. others, one with { Place = new TablePlace(600, 440, TableShape.Round, false) }], [kitchen, door], []));
        await cashier.SeesAsync("Hall · 1 · Free");
        for (var i = 0; i < 100 && (await SpotAsync(cashier, "1"))!.X != 600; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
        Assert.Equal(Spot(600, 440, 92, 92) with { IsRound = true }, Bare(await SpotAsync(cashier, "1")));
        var shapes = await cashier.LookAsync(d => ListOf(d).Pages[0].Shapes);
        Assert.Equal(new PlanLabel("Kitchen", 886, 500, false), Assert.Single(shapes, s => s.Kind == PlanShapeKind.Fixture).Label);
        Assert.Equal("M14 480H26V542H14Z", Assert.Single(shapes, s => s.Kind == PlanShapeKind.Gap).Path);
        Assert.Equal(tables.Sum(t => t.Seats), shapes.Count(s => s.Kind == PlanShapeKind.Seat));
    }

    [Fact]
    public async Task A_table_that_was_moved_stands_in_its_new_place_in_the_window_within_a_second()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        var plan = await node.Counter.AskAsync(new ListTables());
        var tables = plan.Tables.Where(t => t.AreaId == plan.Areas[0].AreaId).ToArray();
        for (var step = 1; step <= 5; step++)
        {
            Table[] moved = [.. tables.Select(t => t.Name == "1" ? t with { Place = new TablePlace(600 + (10 * step), 440, TableShape.Round, false) } : t)];
            var started = Stopwatch.GetTimestamp();
            await node.Counter.SendAsync(new ArrangeArea(plan.Areas[0].AreaId, moved, [], []));
            while ((await SpotAsync(cashier, "1"))?.X != 600 + (10 * step) && Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(3)) await Task.Delay(10, TestContext.Current.CancellationToken);
            Assert.InRange(Stopwatch.GetElapsedTime(started), TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }
    }

    [Fact]
    public async Task A_table_tells_who_serves_it_for_how_long_and_whether_its_food_or_its_payment_waits()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        var groups = (await node.Counter.AskAsync(new ReadMenu())).Groups;
        var place = await node.Counter.SendAsync(new SavePlace(new Place(Guid.NewGuid(), "Main kitchen", 1, true, false, true, [.. groups.Select(g => g.GroupId)])));
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        Assert.Equal("12 free · 0 occupied", await cashier.LookAsync(d => ListOf(d).Summary));

        // Table 3 has eight seats, so there is room for the name and the amount.
        await OrderAsync(cashier, "3");
        await cashier.SeesAsync("3 · Sana · 0 min · Rs 40");
        Assert.Equal((RowTone.Busy, "Sana", "Rs 40", "0 min"), await cashier.LookAsync(d => Read(ListOf(d), "3")));
        await OrderAsync(cashier, "4");
        await cashier.SeesAsync("4 · Sana · 0 min · Rs 40");
        Assert.Equal((RowTone.Busy, null, null, "0 min"), await cashier.LookAsync(d => Read(ListOf(d), "4")));
        Assert.Equal("10 free · 2 occupied", await cashier.LookAsync(d => ListOf(d).Summary));

        foreach (var ticket in await node.Counter.AskAsync(new ListKitchenTickets(place)))
            await node.Counter.SendAsync(new FinishKitchenTicket(ticket.Number, true));
        await WaitForAsync(cashier, "3", RowTone.Ready);
        await WaitForAsync(cashier, "4", RowTone.Ready);
        Assert.Equal((RowTone.Ready, null, null, "Ready"), await cashier.LookAsync(d => Read(ListOf(d), "4")));

        // A room that is not open says it too.
        Assert.Equal(("Ready", RowTone.Ready), await cashier.LookAsync(d => (ListOf(d).Pages[0].Sign, ListOf(d).Pages[0].Tone)));
        Assert.Null(await cashier.LookAsync(d => ListOf(d).Pages[1].Sign));
    }

    [Fact]
    public async Task Guests_who_have_their_invoice_are_seen_from_far_away_with_the_amount()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        foreach (var table in new[] { "3", "4" })
        {
            await OrderAsync(cashier, table);
            await cashier.OpenTableAsync(table);
            await cashier.PressAsync(DeskKey.F6);
            await cashier.PressAsync(DeskKey.F5, DeskKey.ControlP);
            await cashier.SeesAsync("== Receipt ");
            await cashier.PressAsync(DeskKey.Enter);
            await cashier.SeesAsync($"{table} · Awaiting payment");
        }

        Assert.Equal((RowTone.Due, "Sana", "Rs 46.40", "To pay · 0 min"), await cashier.LookAsync(d => Read(ListOf(d), "3")));
        Assert.Equal((RowTone.Due, null, null, "Rs 46.40\n0 min"), await cashier.LookAsync(d => Read(ListOf(d), "4")));
        Assert.Equal("10 free · 2 occupied · 2 to pay", await cashier.LookAsync(d => ListOf(d).Summary));
        Assert.Equal(("To pay", RowTone.Due), await cashier.LookAsync(d => (ListOf(d).Pages[0].Sign, ListOf(d).Pages[0].Tone)));
    }

    [Fact]
    public async Task Guests_who_paid_before_their_food_came_keep_the_table_until_somebody_frees_it()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        var groups = (await node.Counter.AskAsync(new ReadMenu())).Groups;
        var place = await node.Counter.SendAsync(new SavePlace(new Place(Guid.NewGuid(), "Main kitchen", 1, true, false, true, [.. groups.Select(g => g.GroupId)])));
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        foreach (var table in new[] { "3", "4" })
        {
            await OrderAsync(cashier, table);
            await cashier.OpenTableAsync(table);
            await cashier.PressAsync(DeskKey.F6);
            await cashier.PressAsync(DeskKey.F5, DeskKey.Enter);
            await cashier.SeesAsync("== Receipt ");
            await cashier.PressAsync(DeskKey.Enter);
            await WaitForAsync(cashier, table, RowTone.Paid);
        }

        Assert.Equal("Paid · Cooking", (await SpotAsync(cashier, "3"))!.Below);
        Assert.Equal("10 free · 2 occupied", await cashier.LookAsync(d => ListOf(d).Summary));
        foreach (var ticket in await node.Counter.AskAsync(new ListKitchenTickets(place))) await node.Counter.SendAsync(new FinishKitchenTicket(ticket.Number, true));
        await WaitForAsync(cashier, "3", RowTone.Ready);
        await node.Counter.SendAsync(new ServeTickets([1, 2], true));
        await WaitForAsync(cashier, "3", RowTone.Paid);
        Assert.Equal("Paid", (await SpotAsync(cashier, "3"))!.Below);

        // They want dessert, or they leave.
        await cashier.OpenTableAsync("3");
        await cashier.SeesAsync("These guests have paid. Free the table when they leave.");
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("== Table 3");
        await cashier.PressAsync(DeskKey.F1);
        await cashier.OpenTableAsync("4");
        await cashier.PressAsync(DeskKey.Enter);
        await WaitForAsync(cashier, "4", RowTone.None);
        await cashier.SeesAsync("4 · Free");
    }

    [Fact]
    public async Task Joined_tables_are_connected_and_only_the_first_one_has_the_amount()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        Assert.DoesNotContain(await cashier.LookAsync(d => ListOf(d).Pages[0].Shapes), s => s.Kind == PlanShapeKind.Link);
        var tables = (await node.Counter.AskAsync(new ListTables())).Tables;
        var (one, two) = (tables.Single(t => t.Name == "1"), tables.Single(t => t.Name == "2"));
        await cashier.PressAsync(DeskKey.F7);
        foreach (var name in new[] { "1", "2" })
        {
            await cashier.ChooseAsync(name);
            await cashier.PressAsync(DeskKey.Space);
        }

        await cashier.PressAsync(DeskKey.Enter);
        await cashier.AddAsync("naan");
        await cashier.PressAsync(DeskKey.F5, DeskKey.F1);
        await cashier.SeesAsync("2 · with 1");
        Assert.Equal((RowTone.Busy, null, null, "with 1"), await cashier.LookAsync(d => Read(ListOf(d), "2")));
        var link = Assert.Single(await cashier.LookAsync(d => ListOf(d).Pages[0].Shapes), s => s.Kind == PlanShapeKind.Link);
        Assert.Equal((PlanPath.Line(one.Place!.X + 48, one.Place.Y + 38, two.Place!.X + 48, two.Place.Y + 38), RowTone.Busy), (link.Path, link.Tone));
        Assert.Equal("10 free · 2 occupied", await cashier.LookAsync(d => ListOf(d).Summary));
    }

    [Fact]
    public async Task One_press_opens_a_table_and_the_orders_without_a_table_stand_beside_the_room()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await cashier.ClickAsync("Tables", "5");
        await cashier.SeesAsync("== Table 5 ==");
        await cashier.PressAsync(DeskKey.F1, DeskKey.F5);
        await cashier.TypeAsync("Hamid");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.AddAsync("roghni");
        await cashier.PressAsync(DeskKey.F5, DeskKey.F1);
        await cashier.SeesAsync("Hamid · Takeaway · 0 min · Rs 90");
        await cashier.ClickAsync("Takeaway and phone", "Hamid");
        await cashier.SeesAsync("== Hamid ==");
    }

    [Fact]
    public async Task The_line_with_the_pages_says_which_one_is_open_and_how_many_orders_have_no_table()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        Assert.Equal(["Tables*", "Takeaway and phone 0"], await PagesAsync());
        await cashier.PressAsync(DeskKey.F2, DeskKey.F5);
        await cashier.PressAsync(DeskKey.Enter);
        Assert.Equal(["Tables", "Takeaway and phone 0"], await PagesAsync());
        await cashier.AddAsync("roghni");
        await cashier.PressAsync(DeskKey.F5, DeskKey.F2);
        await cashier.SeesAsync("Takeaway · 0 min · 1 Roghni Naan · Rs 90");
        Assert.Equal(["Tables", "Takeaway and phone* 1"], await PagesAsync());

        Task<string[]> PagesAsync() => cashier.LookAsync(d => d.Navigation.Where(a => a.IsPage)
            .Select(a => $"{a.Label}{(a.IsCurrent ? "*" : null)}{(a.Count is { } count ? $" {count}" : null)}").ToArray());
    }

    [Fact]
    public async Task The_arrows_turn_around_in_urdu_but_not_in_the_drawing_of_a_room()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await cashier.PressAsync(DeskKey.F12);
        Assert.Equal("1", await cashier.LookAsync(d => ListOf(d).Chosen!.Title));
        await cashier.PressAsync(DeskKey.Right);
        Assert.Equal("2", await cashier.LookAsync(d => ListOf(d).Chosen!.Title));
        await cashier.PressAsync(DeskKey.F6, DeskKey.Tab);
        var before = await cashier.LookAsync(Method);
        await cashier.PressAsync(DeskKey.Left);
        Assert.Equal(before + 1, await cashier.LookAsync(Method));

        static int Method(Desk desk)
        {
            var list = desk.Dialog!.Parts.OfType<ListPart>().Single(p => p.Shape == ListShape.Tabs);
            desk.Activate(list);
            return list.Rows.ToList().IndexOf(list.Chosen!);
        }
    }

    [Theory]
    [InlineData(0, null, RowTone.Busy)]
    [InlineData(29, null, RowTone.Busy)]
    [InlineData(30, null, RowTone.Late)]
    [InlineData(40, 0, RowTone.Ready)]
    [InlineData(40, 14, RowTone.Ready)]
    [InlineData(40, 15, RowTone.None)]
    public void Food_is_late_after_half_an_hour_and_ready_for_a_quarter(int sentBefore, int? doneBefore, RowTone expected)
    {
        var order = Guid.NewGuid();
        var ticket = new KitchenTicket(
            1, Guid.NewGuid(), order, TicketKind.New, new Modules.Restaurant.Kitchen.Guests("dine-in", null, null), null, [], Now.AddMinutes(-sentBefore), doneBefore is { } done ? Now.AddMinutes(-done) : null);
        Assert.Equal(expected, Cooking.StateOf([ticket], [order], Now));
        Assert.Equal(RowTone.None, Cooking.StateOf([ticket], [Guid.NewGuid()], Now));
        Assert.Equal(RowTone.None, Cooking.StateOf([ticket with { Kind = TicketKind.Cancelled }], [order], Now));
    }

    private static ListPart ListOf(Desk desk) => desk.Screen.Parts.OfType<ListPart>().First();

    private static (RowTone Tone, string? Corner, string? Other, string? Below) Read(ListPart list, string table)
    {
        var row = list.Rows.Single(r => r.Title == table);
        return (row.Tone, row.Spot!.Corner, row.Spot.OtherCorner, row.Spot.Below);
    }

    private static Task<RowSpot?> SpotAsync(Cashier cashier, string table) => cashier.LookAsync(d => ListOf(d).Rows.Single(r => r.Title == table).Spot);

    private static RowSpot Spot(double x, double y, double width, double height) => new(x, y, width, height);

    private static RowSpot? Bare(RowSpot? spot) => spot is null ? null : spot with { Below = null, Corner = null, OtherCorner = null };

    private static async Task OrderAsync(Cashier cashier, string table)
    {
        await cashier.OpenTableAsync(table);
        await cashier.AddAsync("naan");
        await cashier.PressAsync(DeskKey.F5, DeskKey.F1);
        await cashier.SeesAsync("== Tables ==");
    }

    private static async Task WaitForAsync(Cashier cashier, string table, RowTone tone)
    {
        for (var i = 0; i < 200; i++)
        {
            if ((await cashier.LookAsync(d => Read(ListOf(d), table))).Tone == tone) return;
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Fail($"Table {table} never becomes {tone}.\n{await cashier.ReadAsync()}");
    }
}
