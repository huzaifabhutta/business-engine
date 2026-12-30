using System.Globalization;
using App.Desk.Parts;
using Engine.Contracts.Orders;
using Engine.Contracts.Settings;
using Engine.Runtime.Settings;
using Modules.Restaurant;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;

namespace App.Desk.Tests;

/// <summary>A business works a whole day without a part of the program, from the opening float to the reports.</summary>
public sealed class DayWithoutPartsTests
{
    private const decimal Karahi = 1_800;
    private const decimal Naan = 40;

    [Theory]
    [InlineData]
    [InlineData(RestaurantModule.TableService)]
    [InlineData(RestaurantModule.KitchenDisplay)]
    [InlineData(EngineParts.Credit)]
    [InlineData(RestaurantModule.TableService, RestaurantModule.KitchenDisplay, EngineParts.Credit)]
    public async Task A_whole_day_ends_with_the_right_cash_and_reports_that_agree(params string[] off)
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        var groups = (await node.Counter.AskAsync(new ReadMenu())).Groups;
        var kitchen = new Place(Guid.NewGuid(), "Main kitchen", 1, true, false, true, [.. groups.Select(g => g.GroupId)]);
        await node.Counter.SendAsync(new SavePlace(kitchen));
        foreach (var part in off) await node.Counter.SendAsync(new SwitchPart(part, false));
        var (hasTables, hasDisplay) = (!off.Contains(RestaurantModule.TableService), !off.Contains(RestaurantModule.KitchenDisplay));

        await using var counter = await Cashier.SignInAsync(node, "Hamza", station: "2");
        await counter.PressAsync(DeskKey.F4, DeskKey.F5);
        await counter.TypeAsync("5000");
        await counter.PressAsync(DeskKey.Enter);

        // Guests who eat here pay in cash.
        if (hasTables) await counter.OpenTableAsync("4");
        else await counter.PressForNewScreenAsync(DeskKey.F1);
        await AddKarahiAsync(counter);
        await counter.PressAsync(DeskKey.F5);
        await counter.SeesAsync("* Order sent to the kitchen");
        await counter.PressAsync(DeskKey.F6);
        await PayAsync(counter, DeskKey.F5, 1);
        await counter.SeesAsync(hasTables ? "== Tables ==" : "== Dine-in ==");

        // Somebody takes the food along and pays with a card.
        await counter.PressAsync(DeskKey.F2, DeskKey.F5);
        await counter.TypeAsync("Ali");
        await counter.PressAsync(DeskKey.Enter);
        await AddKarahiAsync(counter);
        await counter.PressAsync(DeskKey.F5);
        await counter.SeesAsync("* Order sent to the kitchen");
        await counter.PressAsync(DeskKey.F6);
        await PayAsync(counter, DeskKey.F6, 2);

        // Another one changes their mind after the kitchen was told.
        await counter.PressAsync(DeskKey.F2, DeskKey.F5);
        await counter.TypeAsync("Hamid");
        await counter.PressAsync(DeskKey.Enter);
        await counter.AddAsync("roghni");
        await counter.PressAsync(DeskKey.F5, DeskKey.F8);
        await counter.TypeAsync("Changed their mind");
        await counter.PressAsync(DeskKey.Enter);
        await counter.SeesAsync("* Order cancelled");
        Assert.Empty(await node.Counter.AskAsync(new ListOpenOrders()));

        // The kitchen was told each time, on its screen or on paper only.
        if (hasDisplay)
        {
            Assert.Equal(4, (await node.Counter.AskAsync(new ListKitchenTickets(kitchen.PlaceId))).Count);
        }
        else
        {
            Assert.Equal("module.off", (await node.Counter.RefusalAsync(new ListKitchenTickets(kitchen.PlaceId))).Code);
        }

        var net = Karahi + Naan;
        var expected = 5_000 + (net * 1.16m);
        await counter.PressAsync(DeskKey.F4, DeskKey.Enter);
        await counter.GoToAsync("Counted total");
        await counter.TypeAsync(expected.ToString(CultureInfo.InvariantCulture));
        await counter.PressAsync(DeskKey.Enter, DeskKey.F8, DeskKey.Enter);
        await counter.SeesAsync("Balanced");
        await counter.PressAsync(DeskKey.Enter);

        // Every report that is offered opens, and those about sales agree.
        await counter.GoToAsync("Reports");
        var reports = (await counter.RowsAsync("Reports")).ToArray();
        Assert.Equal(hasTables, reports.Contains("Table sales"));
        foreach (var report in reports)
        {
            await counter.GoToAsync("Reports");
            await counter.ChooseAsync(report);
            await counter.SeesAsync($"== {report} ==");
            if (report is "Sales summary" or "Payment methods" or "Tax" or "Waiter sales" or "Item sales" or "Table sales")
                await counter.SeesAsync($"Rs {net * 2.24m:#,0.00}".Replace(".00", string.Empty, StringComparison.Ordinal));
        }
    }

    private static async Task AddKarahiAsync(Cashier counter)
    {
        await counter.AddAsync("karahi chicken");
        await counter.PressAsync(DeskKey.Right, DeskKey.Enter);
        await counter.AddAsync("naan");
    }

    private static async Task PayAsync(Cashier counter, DeskKey way, int number)
    {
        await counter.PressAsync(way, DeskKey.Enter);
        await counter.SeesAsync($"== Receipt LHR-2-{number:000000} ==");
        await counter.PressAsync(DeskKey.Enter);
    }
}
