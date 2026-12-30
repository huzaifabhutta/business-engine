using Microsoft.Playwright;
using Modules.Restaurant.Tables;

namespace App.Screens.Tests;

/// <summary>An owner or manager arranges the rooms of the restaurant.</summary>
[Trait("Speed", "Slow")]
public sealed class FloorPlanTests(Browser browser)
{
    [Fact]
    public async Task Whatever_the_mouse_does_to_a_room_the_engine_accepts_and_saves()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await OpenAsync(node, "Ayesha", RestaurantNode.OwnerPin);
        var before = await ReadAsync(node, "1");
        await DragAsync(owner, "1", 480, 500);
        await SaveAsync(owner);
        Assert.NotEqual(before.Place, (await ReadAsync(node, "1")).Place);

        // Wherever a table is dropped, it stays there or goes back, and never lies on another one.
        var random = new Random(35);
        for (var i = 0; i < 25; i++) await DragAsync(owner, $"{random.Next(1, 9)}", random.Next(-50, 1000), random.Next(-50, 640));
        var shown = await PlacesAsync(owner);
        await SaveAsync(owner);
        await owner.Page.ReloadAsync();
        await Assertions.Expect(owner.TableCard("1")).ToBeVisibleAsync();
        Assert.Equal(shown, await PlacesAsync(owner));
        await owner.PictureAsync("plan-after-dragging");
    }

    [Fact]
    public async Task A_table_dropped_on_another_one_goes_back_to_its_place()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var manager = await OpenAsync(node, "Hamza", RestaurantNode.StaffPin);
        var before = await PlacesAsync(manager);
        var target = (await manager.TableCard("2").BoundingBoxAsync())!;
        await StartDragAsync(manager, "1", target.X + (target.Width / 2), target.Y + (target.Height / 2));
        await Assertions.Expect(manager.Page.Locator(".misplaced")).ToHaveCountAsync(1);
        await manager.PictureAsync("plan-misplaced");
        await manager.Page.Mouse.UpAsync();
        await manager.SeesAsync("The table is back in its place.");
        Assert.Equal(before, await PlacesAsync(manager));
        await Assertions.Expect(manager.Page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true })).ToBeDisabledAsync();
    }

    [Fact]
    public async Task A_whole_room_is_arranged_with_the_keyboard_alone_and_each_step_can_be_undone()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await OpenAsync(node, "Ayesha", RestaurantNode.OwnerPin);
        var keys = owner.Page.Keyboard;
        var start = await PlacesAsync(owner);

        await owner.TableCard("8").FocusAsync();
        await keys.PressAsync("ArrowDown");
        await keys.PressAsync("ArrowRight");
        var moved = await PlacesAsync(owner);
        Assert.NotEqual(start, moved);
        await PressFocusedAsync(owner, "Turn");
        await PressFocusedAsync(owner, "One seat more");
        await owner.FillAsync("Name or number", "Window");
        await keys.PressAsync("Enter");
        await Assertions.Expect(owner.TableCard("Window")).ToHaveAttributeAsync("aria-label", "Table Window, 5 seats");
        await PressFocusedAsync(owner, "Copy");
        await Assertions.Expect(owner.TableCard("8")).ToHaveCountAsync(1);
        await PressFocusedAsync(owner, "Close");
        await PressFocusedAsync(owner, "Door");
        await PressFocusedAsync(owner, "Close");
        await PressFocusedAsync(owner, "Round");
        await owner.TableCard("7").FocusAsync();
        await keys.PressAsync("Delete");
        await Assertions.Expect(owner.TableCard("7")).ToHaveCountAsync(0);
        await PressFocusedAsync(owner, "Save");
        await SavedAsync(owner);

        var plan = await node.Node.Counter.AskAsync(new ListTables());
        var window = plan.Tables.Single(t => t.Name == "Window");
        Assert.Equal((5, true), (window.Seats, window.Place!.IsTurned));
        Assert.Equal(RoomPartKind.Door, Assert.Single(plan.Parts).Kind);
        Assert.False(plan.Tables.Single(t => t.Name == "7").IsActive);
        Assert.Contains(plan.Tables, t => t.IsActive && t.Place?.Shape == TableShape.Round);

        // Every step back, until all is as it was.
        var saved = await PlacesAsync(owner);
        await owner.TableCard("1").FocusAsync();
        for (var i = 0; i < 6; i++) await keys.PressAsync("ArrowDown");
        await owner.TableCard("2").FocusAsync();
        await keys.PressAsync("Delete");
        Assert.NotEqual(saved, await PlacesAsync(owner));
        await owner.TableCard("1").FocusAsync();
        for (var i = 0; i < 7; i++) await keys.PressAsync("Control+z");
        Assert.Equal(saved, await PlacesAsync(owner));
        await Assertions.Expect(owner.Page.GetByRole(AriaRole.Button, new() { Name = "Undo" })).ToBeDisabledAsync();
    }

    [Fact]
    public async Task A_finger_moves_tables_and_doors()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await OpenAsync(node, "Ayesha", RestaurantNode.OwnerPin, 820, 1180);
        await owner.PressExactlyAsync("Door");
        await SaveAsync(owner);
        var door = (await node.Node.Counter.AskAsync(new ListTables())).Parts.Single();
        var room = (await owner.Page.Locator(".room").BoundingBoxAsync())!;

        await TouchAsync(owner, owner.Page.Locator(".room .part"), room.X + 5, room.Y + (room.Height / 2));
        await TouchAsync(owner, owner.TableCard("5"), room.X + (room.Width * .6f), room.Y + (room.Height * .8f));
        await SaveAsync(owner);
        var plan = await node.Node.Counter.AskAsync(new ListTables());
        Assert.NotEqual(door, plan.Parts.Single());
        Assert.Equal(16, plan.Parts.Single().X);
        Assert.InRange(plan.Tables.Single(t => t.Name == "5").Place!.Y, 380, 480);
    }

    [Fact]
    public async Task Areas_are_added_named_ordered_and_switched_off()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await OpenAsync(node, "Ayesha", RestaurantNode.OwnerPin);
        await owner.PressExactlyAsync("Add area");
        await owner.FillAsync("Name", "hall");
        await owner.SeesAsync("This name is already in use.");
        await owner.FillAsync("Name", "Garden");
        await owner.Page.Keyboard.PressAsync("Enter");
        await owner.PressExactlyAsync("Long");
        await owner.PressExactlyAsync("Close");
        await owner.PressExactlyAsync("Move earlier");
        await SaveAsync(owner);
        var plan = await node.Node.Counter.AskAsync(new ListTables());
        Assert.Equal(["Hall", "Garden", "Roof"], plan.Areas.Select(a => a.Name));
        Assert.Equal(("1", 8), plan.Tables.Where(t => t.AreaId == plan.Areas[1].AreaId).Select(t => (t.Name[..1], t.Seats)).Single());

        // An area with tables stays. Without them it can go, and come back.
        await Assertions.Expect(owner.Page.GetByRole(AriaRole.Button, new() { Name = "Switch this area off" })).ToBeDisabledAsync();
        await owner.Page.Locator(".room .table").ClickAsync();
        await owner.PressExactlyAsync("Remove table");
        await owner.PressExactlyAsync("Switch this area off");
        await SaveAsync(owner);
        Assert.False((await node.Node.Counter.AskAsync(new ListTables())).Areas.Single(a => a.Name == "Garden").IsActive);
        await owner.PressExactlyAsync("Use Garden again");
        await Assertions.Expect(owner.Page.Locator(".plan-head .groups button")).ToHaveTextAsync(["Hall", "Garden", "Roof", "Add area"]);
    }

    [Fact]
    public async Task A_name_counts_while_it_is_typed_and_is_undone_as_a_whole_and_never_saved_when_it_cannot_be()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await OpenAsync(node, "Ayesha", RestaurantNode.OwnerPin);
        var name = owner.Page.GetByLabel("Name or number");
        await owner.TableCard("8").ClickAsync();
        await name.SelectTextAsync();
        await name.PressSequentiallyAsync("Near the stairs");
        await Assertions.Expect(owner.TableCard("Near the stairs")).ToBeVisibleAsync();
        await owner.PressExactlyAsync("Undo");
        await Assertions.Expect(name).ToHaveValueAsync("8");
        await Assertions.Expect(owner.Page.GetByRole(AriaRole.Button, new() { Name = "Undo" })).ToBeDisabledAsync();

        // Table 12 exists on the roof. Neither that nor the "1" before it is saved.
        await name.SelectTextAsync();
        await name.PressSequentiallyAsync("12");
        await owner.SeesAsync("This name is already in use.");
        await Assertions.Expect(name).ToHaveValueAsync("12");
        await Assertions.Expect(owner.TableCard("8")).ToBeVisibleAsync();
        await name.PressSequentiallyAsync("a");
        await SaveAsync(owner);
        Assert.Equal(8, (await node.Node.Counter.AskAsync(new ListTables())).Tables.Count(t => t.Name is "1" or "2" or "3" or "4" or "5" or "6" or "7" or "12a"));
    }

    [Fact]
    public async Task What_is_not_saved_yet_survives_a_lost_connection_and_a_closed_window()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await OpenAsync(node, "Ayesha", RestaurantNode.OwnerPin);
        await owner.PressExactlyAsync("Kitchen");
        await DragAsync(owner, "3", 500, 480);
        var shown = await PlacesAsync(owner);
        await owner.Page.Context.SetOfflineAsync(true);
        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("No connection.");
        Assert.Equal(shown, await PlacesAsync(owner));
        await owner.Page.Context.SetOfflineAsync(false);

        await owner.Page.ReloadAsync();
        await owner.SeesAsync("These are your changes from before.");
        Assert.Equal(shown, await PlacesAsync(owner));
        await SaveAsync(owner);
        await Assertions.Expect(owner.Page.GetByText("These are your changes from before.")).ToHaveCountAsync(0);
        await owner.Page.ReloadAsync();
        await Assertions.Expect(owner.TableCard("3")).ToBeVisibleAsync();
        Assert.Equal(shown, await PlacesAsync(owner));
    }

    [Fact]
    public async Task Nobody_loses_what_somebody_else_changed_at_the_same_time()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await OpenAsync(node, "Ayesha", RestaurantNode.OwnerPin);
        var manager = await OpenAsync(node, "Hamza", RestaurantNode.StaffPin);
        await DragAsync(owner, "1", 200, 440);
        await manager.PressExactlyAsync("Square");
        await SaveAsync(manager);
        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("Someone else changed this room in the meantime.");
        await owner.PressExactlyAsync("Discard changes");
        await Assertions.Expect(owner.TableCard("9")).ToHaveCountAsync(0);
        await Assertions.Expect(owner.Page.Locator(".room .table")).ToHaveCountAsync(9);

        // Without changes of its own, a page follows by itself.
        await manager.TableCard("13").ClickAsync();
        await manager.PressExactlyAsync("Remove table");
        await SaveAsync(manager);
        await Assertions.Expect(owner.Page.Locator(".room .table")).ToHaveCountAsync(8);
    }

    [Fact]
    public async Task The_plan_can_be_read_and_pressed_on_every_device_in_both_languages()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await OpenAsync(node, "Ayesha", RestaurantNode.OwnerPin);
        foreach (var part in new[] { "Wall", "Counter", "Kitchen", "Door" })
        {
            await owner.PressExactlyAsync(part);
            await owner.PressExactlyAsync("Close");
        }

        await Readable.CheckAsync(owner, "Floor plan", "plan");
        await Readable.CheckBothAsync(owner, "Floor plan");
        await owner.TableCard("3").ClickAsync();
        await Readable.CheckBothAsync(owner, "A table of the floor plan");
        await owner.TableCard("3").ClickAsync();
        await owner.PictureAsync("plan-table");
        await owner.PressExactlyAsync("اردو");
        await owner.TableCard("3").ClickAsync();
        await owner.PictureAsync("plan-table-urdu");
    }

    private static async Task<Tablet> OpenAsync(RestaurantNode node, string person, string pin, int width = 1366, int height = 768)
    {
        var tablet = await node.AddAsync(person, pin, width, height);
        await tablet.GoToAsync("Floor plan");
        await Assertions.Expect(tablet.TableCard("1")).ToBeVisibleAsync();
        return tablet;
    }

    private static async Task SaveAsync(Tablet tablet)
    {
        await tablet.PressExactlyAsync("Save");
        await SavedAsync(tablet);
    }

    /// <summary>As long as something is not saved, it can be given up.</summary>
    private static Task SavedAsync(Tablet tablet) => Assertions.Expect(tablet.Page.GetByRole(AriaRole.Button, new() { Name = "Discard changes" })).ToBeDisabledAsync();

    private static async Task<Table> ReadAsync(RestaurantNode node, string name) => (await node.Node.Counter.AskAsync(new ListTables())).Tables.Single(t => t.Name == name);

    /// <summary>Everything in the open room with its place.</summary>
    private static Task<string> PlacesAsync(Tablet tablet) => tablet.Page.EvaluateAsync<string>(
        "() => [...document.querySelectorAll('.room > button')].map(b => `${b.getAttribute('aria-label')} ${b.getAttribute('style')}`).sort().join('\\n')");

    /// <summary>Drags the middle of a table to a point of the room.</summary>
    private static async Task DragAsync(Tablet tablet, string table, float x, float y)
    {
        var room = (await tablet.Page.Locator(".room").BoundingBoxAsync())!;
        var scale = room.Width / 960;
        await StartDragAsync(tablet, table, room.X + (x * scale), room.Y + (y * scale));
        await tablet.Page.Mouse.UpAsync();
    }

    private static async Task StartDragAsync(Tablet tablet, string table, float x, float y)
    {
        var from = (await tablet.TableCard(table).BoundingBoxAsync())!;
        await tablet.Page.Mouse.MoveAsync(from.X + (from.Width / 2), from.Y + (from.Height / 2));
        await tablet.Page.Mouse.DownAsync();
        await tablet.Page.Mouse.MoveAsync(x, y, new() { Steps = 4 });
    }

    private static async Task TouchAsync(Tablet tablet, ILocator what, float x, float y)
    {
        var from = (await what.BoundingBoxAsync())!;
        var (startX, startY) = (from.X + (from.Width / 2), from.Y + (from.Height / 2));
        var session = await tablet.Page.Context.NewCDPSessionAsync(tablet.Page);
        await SendAsync("touchStart", startX, startY);
        for (var i = 1; i <= 5; i++) await SendAsync("touchMove", startX + ((x - startX) * i / 5), startY + ((y - startY) * i / 5));
        await session.SendAsync("Input.dispatchTouchEvent", new() { ["type"] = "touchEnd", ["touchPoints"] = Array.Empty<object>() });

        Task SendAsync(string type, float atX, float atY) => session.SendAsync(
            "Input.dispatchTouchEvent", new() { ["type"] = type, ["touchPoints"] = new[] { new Dictionary<string, object> { ["x"] = atX, ["y"] = atY } } });
    }

    /// <summary>Presses a button without the mouse.</summary>
    private static async Task PressFocusedAsync(Tablet tablet, string words)
    {
        await tablet.Page.GetByRole(AriaRole.Button, new() { Name = words, Exact = true }).First.FocusAsync();
        await tablet.Page.Keyboard.PressAsync("Enter");
    }
}
