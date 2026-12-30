using App.Desk.Parts;
using Engine.Contracts.Items;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;

namespace App.Desk.Tests;

/// <summary>What an order shows while it grows, up to the moment when the guests say how they pay.</summary>
public sealed class BillTests
{
    [Fact]
    public async Task Both_totals_stand_below_the_order_before_the_guests_decide()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        await cashier.OpenTableAsync("4");
        Assert.Empty(await cashier.RowsAsync("Pay"));
        await cashier.ClickAsync("Menu", "Chicken Karahi", "Full");

        // Also before the order is sent, because guests ask for the price while they choose.
        await SeesTotalsAsync(cashier, "Cash · including Rs 288 tax · Rs 2,088", "Card or digital · including Rs 144 tax · Rs 1,944");
        await cashier.PressAsync(DeskKey.Plus);
        await SeesTotalsAsync(cashier, "Cash · including Rs 576 tax · Rs 4,176", "Card or digital · including Rs 288 tax · Rs 3,888");
        await cashier.SeesAsync("Subtotal Rs 3,600");
    }

    [Fact]
    public async Task A_press_on_a_total_takes_the_order_to_that_way_of_paying_once_it_is_saved()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        await cashier.OpenTableAsync("4");
        await cashier.ClickAsync("Menu", "Chicken Karahi", "Full");
        Assert.True(await cashier.LookAsync(d => ListOf(d, "Pay").Rows.All(r => r.IsFaint)));
        await cashier.ClickAsync("Pay", "Cash");
        await cashier.SeesAsync("== Table 4 ==");
        await cashier.SeesAsync("! Save the order first.");

        await cashier.PressAsync(DeskKey.F5);
        Assert.False(await cashier.LookAsync(d => ListOf(d, "Pay").Rows.Any(r => r.IsFaint)));
        await cashier.ClickAsync("Pay", "Card or digital");
        await cashier.SeesAsync("== Pay: Table 4 ==");
        await cashier.SeesAsync("Enter Charge Rs 1,944");
        await cashier.PressAsync(DeskKey.Escape);
        await cashier.ClickAsync("Pay", "Cash");
        await cashier.SeesAsync("Enter Charge Rs 2,088");

        // With the keyboard, F6 leads there, and nothing is chosen yet.
        await cashier.PressAsync(DeskKey.Escape, DeskKey.F6);
        await cashier.SeesAsync("== Pay: Table 4 ==");
        await cashier.DoesNotSeeAsync("Enter Charge");
    }

    [Fact]
    public async Task One_press_on_a_size_adds_the_dish_and_the_tile_counts_what_was_taken()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await cashier.OpenTableAsync("4");
        var karahi = await RowAsync(cashier, "Chicken Karahi");
        Assert.Equal([("Half", "Rs 950"), ("Full", "Rs 1,800")], karahi.Choices.Select(c => (c.Label, c.Value)));
        Assert.Null(karahi.Taken);
        await cashier.ClickAsync("Menu", "Chicken Karahi", "Half");
        await cashier.ClickAsync("Menu", "Chicken Karahi", "Half");
        await cashier.ClickAsync("Menu", "Chicken Karahi", "Full");
        Assert.Equal(["2 · Chicken Karahi, Half · Rs 1,900", "1 · Chicken Karahi, Full · Rs 1,800"], await cashier.RowsAsync("Order"));
        Assert.Equal("3", (await RowAsync(cashier, "Chicken Karahi")).Taken);
        Assert.Null((await RowAsync(cashier, "Mutton Karahi")).Taken);

        // The name asks for everything else, such as something extra or a wish.
        await cashier.ClickAsync("Menu", "Chicken Karahi");
        await cashier.SeesAsync("== Chicken Karahi ==");
        await cashier.SeesAsync("Boneless");
    }

    [Fact]
    public async Task A_size_that_is_sold_out_cannot_be_taken_from_the_tile()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        var karahi = (await node.Counter.AskAsync(new ListItems())).Single(i => i.Name == "Chicken Karahi").ItemId;
        var full = (await node.Counter.AskAsync(new ReadMenu())).Dishes.Single(d => d.ItemId == karahi).Sizes.Single(s => s.Name == "Full").SizeId;
        await cashier.OpenTableAsync("4");
        await node.Counter.SendAsync(new ChangeAvailability(karahi, full, Availability.SoldOut));
        for (var i = 0; i < 200 && (await RowAsync(cashier, "Chicken Karahi")).Choices[1].IsEnabled; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
        Assert.Equal([true, false], (await RowAsync(cashier, "Chicken Karahi")).Choices.Select(c => c.IsEnabled));
        await cashier.ClickAsync("Menu", "Chicken Karahi", "Full");
        Assert.Empty(await cashier.RowsAsync("Order"));
    }

    [Fact]
    public async Task What_the_kitchen_has_stands_apart_from_what_is_new()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await cashier.OpenTableAsync("4");
        await cashier.AddAsync("roghni");
        Assert.Equal(["New items"], await GroupsAsync(cashier));
        await cashier.PressAsync(DeskKey.F5);
        Assert.Equal(["Saved items"], await GroupsAsync(cashier));

        // As soon as there is a kitchen, saving also means that it knows.
        var groups = (await node.Counter.AskAsync(new ReadMenu())).Groups;
        await node.Counter.SendAsync(new SavePlace(new Place(Guid.NewGuid(), "Main kitchen", 1, true, false, true, [.. groups.Select(g => g.GroupId)])));
        await cashier.SeesAsync("In the kitchen · 1 · Roghni Naan");
        await cashier.AddAsync("margarita");
        Assert.Equal(["In the kitchen", "New items"], await GroupsAsync(cashier));
    }

    [Fact]
    public async Task A_first_press_on_a_line_only_chooses_it_and_offers_what_can_be_done_with_it()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await cashier.OpenTableAsync("4");
        await cashier.AddAsync("roghni");
        await cashier.AddAsync("margarita");
        await cashier.ClickAsync("Order", "Roghni Naan");
        Assert.Null(await cashier.LookAsync(d => d.Dialog));
        Assert.Equal("Roghni Naan", await cashier.LookAsync(d => ListOf(d, "Order").Chosen!.Title));
        Assert.Equal(
            ["Note for the kitchen True", "One more True", "One less False", "Remove True"],
            await cashier.LookAsync(d => d.Screen.Actions.Where(a => a.IsForRow).Select(a => $"{a.Label} {a.IsEnabled}").ToArray()));
        await cashier.ClickAsync("Order", "Roghni Naan");
        await cashier.SeesAsync("== Roghni Naan ==");
        await cashier.PressAsync(DeskKey.F8);
        Assert.Equal(["1 · Mint Margarita · Rs 280"], await cashier.RowsAsync("Order"));
    }

    [Fact]
    public async Task The_parts_of_the_menu_change_with_the_arrows_and_the_page_keys()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await cashier.OpenTableAsync("4");
        await cashier.PressAsync(DeskKey.PageDown, DeskKey.PageDown);
        await cashier.SeesAsync("Mint Margarita");
        await cashier.GoToAsync("Categories");
        await cashier.PressAsync(DeskKey.Up);
        Assert.Equal(2, (await cashier.RowsAsync("Menu")).Length);
        await cashier.ClickAsync("Categories", "Karahi & Handi");
        Assert.Equal(3, (await cashier.RowsAsync("Menu")).Length);
    }

    private static ListPart ListOf(Desk desk, string label) => desk.Screen.Parts.OfType<ListPart>().Single(p => p.Label == label);

    private static Task<Row> RowAsync(Cashier cashier, string dish) => cashier.LookAsync(d => ListOf(d, "Menu").Rows.Single(r => r.Title == dish));

    private static Task<string?[]> GroupsAsync(Cashier cashier) => cashier.LookAsync(d => ListOf(d, "Order").Rows.Select(r => r.Group).Distinct().ToArray());

    private static async Task SeesTotalsAsync(Cashier cashier, params string[] expected)
    {
        await cashier.SeesAsync(expected[0]);
        Assert.Equal(expected, await cashier.RowsAsync("Pay"));
    }
}
