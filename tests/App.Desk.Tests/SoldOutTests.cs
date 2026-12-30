using App.Desk.Parts;
using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Modules.Restaurant.Menu;

namespace App.Desk.Tests;

public sealed class SoldOutTests
{
    [Fact]
    public async Task The_window_marks_what_is_sold_out_elsewhere_and_does_not_add_it()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        var items = await node.Counter.AskAsync(new ListItems());
        var (naan, karahi) = (items.Single(i => i.Name == "Roghni Naan").ItemId, items.Single(i => i.Name == "Chicken Karahi").ItemId);
        var full = (await node.Counter.AskAsync(new ReadMenu())).Dishes.Single(d => d.ItemId == karahi).Sizes.Single(s => s.Name == "Full").SizeId;

        await cashier.OpenTableAsync("1");
        await cashier.AddAsync("roghni");
        await node.Counter.SendAsync(new ChangeAvailability(naan, null, Availability.SoldOutToday));
        await node.Counter.SendAsync(new ChangeAvailability(karahi, full, Availability.SoldOut));
        await cashier.SeesAsync("1 · Roghni Naan · Rs 90 · Unavailable");
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("! This order contains unavailable items.");
        await cashier.AddAsync("roghni");
        await cashier.SeesAsync("! Roghni Naan: Unavailable");
        Assert.Single(await cashier.RowsAsync("Order"));

        // Only the other size is offered.
        await cashier.PressAsync(DeskKey.Escape);
        await cashier.AddAsync("karahi chick");
        await cashier.SeesAsync("== Chicken Karahi ==");
        await cashier.DoesNotSeeAsync("Full");
        await cashier.PressAsync(DeskKey.Enter);
        Assert.Equal(2, (await cashier.RowsAsync("Order")).Length);

        await node.Counter.SendAsync(new ChangeAvailability(naan, null, Availability.Available));
        await cashier.SeesAsync("1 · Roghni Naan · Rs 90 · New");
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("* Order saved");
        Assert.Equal(2, Assert.Single(await node.Counter.AskAsync(new ListOpenOrders())).Content.Lines.Count);
    }
}
