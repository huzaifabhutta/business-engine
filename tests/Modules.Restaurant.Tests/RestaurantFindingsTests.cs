using Engine.Contracts.Findings;
using Engine.Contracts.Orders;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Engine.Runtime.Items;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Findings;
using Engine.Storage.Tests.Modules.Restaurant;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;

namespace Modules.Restaurant.Tests;

/// <summary>The restaurant opened on Monday, 28 December. Each period is a week or four from then on.</summary>
public sealed class RestaurantFindingsTests(PostgresServer server)
{
    private static readonly DateOnly First = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task A_kitchen_that_became_slower_is_named_and_one_that_is_much_slower_than_the_others(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        diner.Site.Role = StaffRole.Owner;
        var (kitchen, tandoor) = await diner.OpenKitchensAsync();
        await diner.Till.SendAsync(new SavePlace(tandoor with { HasScreen = true }));
        await SellAsync(diner, 14);
        await CookAsync(diner, 30, 12, 10);
        diner.Site.Time.Now += TimeSpan.FromDays(7);
        await CookAsync(diner, 30, 15, 4);
        diner.Site.Time.Now += TimeSpan.FromDays(7);

        // The kitchen needs 3 minutes more, which is a quarter. The tandoor needs 6 less.
        var found = await AskAsync(diner, 1);
        Assert.Equal(
            [
                new("restaurant.kitchen-faster", FindingTone.Good, "Tandoor", ColumnKind.Minutes, 4, 10, "restaurant.kitchen-times"),
                new("restaurant.kitchen-slower", FindingTone.Bad, "Kitchen", ColumnKind.Minutes, 15, 12, "restaurant.kitchen-times"),
                new("restaurant.kitchen-slowest", FindingTone.Notice, "Kitchen", ColumnKind.Minutes, 15, 4, "restaurant.kitchen-times"),
            ],
            found);
        Assert.Equal([("Kitchen", 15m), ("Tandoor", 4m)], (await RunAsync(diner, found[0].Report, 1)).Select(r => ((string)r[0]!, (decimal)r[2]!)));

        // As soon as a third of the orders is never marked as done, nobody knows how long they took.
        diner.Site.Time.Now -= TimeSpan.FromDays(7);
        for (var i = 0; i < 15; i++) await diner.Till.SendAsync(new PlaceOrder(diner.Order(diner.One, Diner.Line(diner.Karahi, diner.Half))));
        diner.Site.Time.Now += TimeSpan.FromDays(7);
        Assert.Equal(["Tandoor"], (await AskAsync(diner, 1)).Select(f => f.Subject));
        Assert.NotEqual(kitchen.PlaceId, tandoor.PlaceId);
    }

    [Fact]
    public async Task With_29_orders_a_kitchen_is_not_judged()
    {
        await using var diner = await Diner.OpenAsync(DatabaseKind.Sqlite, server);
        diner.Site.Role = StaffRole.Owner;
        await diner.OpenKitchensAsync();
        await SellAsync(diner, 14);
        await CookAsync(diner, 30, 12);
        diner.Site.Time.Now += TimeSpan.FromDays(7);
        await CookAsync(diner, 29, 40);
        var last = diner.Site.Time.Now;
        diner.Site.Time.Now = last.AddDays(7);
        Assert.Empty(await AskAsync(diner, 1));
        diner.Site.Time.Now = last;
        await CookAsync(diner, 1, 40);
        diner.Site.Time.Now = last.AddDays(7);
        Assert.Equal("restaurant.kitchen-slower", Assert.Single(await AskAsync(diner, 1)).Name);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Dishes_that_hardly_anybody_orders_are_named_but_none_that_is_new_or_hidden_or_was_away(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        diner.Site.Role = StaffRole.Owner;
        var season = new MenuGroup(Guid.NewGuid(), "Ramadan", 3, true);
        await diner.Till.SendAsync(new SaveMenuGroup(season));
        var (dishes, items) = (new Dictionary<string, Dish>(), new Dictionary<string, Item>());
        foreach (var name in new[] { "Nobody", "Rare", "Enough", "Hidden", "Back", "Season" }) dishes[name] = await AddAsync(name, name == "Season" ? season.GroupId : diner.Main.GroupId);
        await diner.Till.SendAsync(new SaveDish(dishes["Back"] with { IsActive = false }));
        await diner.Till.SendAsync(new SaveMenuGroup(season with { IsActive = false }));
        Assert.Empty(await AskAsync(diner, 4));

        // The period starts on the next day.
        diner.Site.Time.Now += TimeSpan.FromDays(3);
        await AddAsync("New", diner.Main.GroupId);
        await diner.Till.SendAsync(new SaveDish(dishes["Hidden"] with { IsActive = false }));
        await diner.Till.SendAsync(new SaveDish(dishes["Back"]));
        await diner.Till.SendAsync(new SaveMenuGroup(season));
        await diner.Till.SendAsync(new SaveDish(dishes["Nobody"] with { Position = 9 }));
        diner.Site.Time.Now = new DateTimeOffset(First.AddDays(29), new TimeOnly(10, 0), TimeSpan.Zero);

        // 400 bills and one more: each dish must be on at least 3 of them.
        var weeks = new SoldWeeks(diner.Till);
        await weeks.SellAsync(First.AddDays(1), First.AddDays(20), diner.Karahi, 10, 20);
        await weeks.SellAsync(First.AddDays(1), First.AddDays(20), diner.Naan, 10, 20);
        await weeks.SellAsync(First.AddDays(3), First.AddDays(3), items["Rare"], 2, 20);
        await weeks.SellAsync(First.AddDays(3), First.AddDays(3), items["Enough"], 3, 20);
        Assert.Equal([("Nobody", 0m), ("Rare", 2m)], (await AskAsync(diner, 4)).Select(f => (f.Subject!, f.Value)));
        Assert.Equal([("Rare", 2m)], (await RunAsync(diner, "restaurant.sales-by-dish", 4)).Where(r => (string)r[1]! is "Rare" or "Nobody").Select(r => ((string)r[1]!, (decimal)r[2]!)));
        Assert.Empty(await AskAsync(diner, 1));

        async Task<Dish> AddAsync(string name, Guid group)
        {
            items[name] = Sample.Item(name, name, 50);
            await diner.Till.SendAsync(new SaveItem(items[name]));
            var dish = new Dish(items[name].ItemId, group, 5, true, [new DishSize(Guid.NewGuid(), null, 50)]);
            await diner.Till.SendAsync(new SaveDish(dish));
            return dish;
        }
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_waiter_is_named_only_when_three_times_as_many_of_their_orders_are_cancelled(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        diner.Site.Role = StaffRole.Owner;
        var (_, tandoor) = await diner.OpenKitchensAsync();
        await SellAsync(diner, 7);

        // Each order goes to two screens, and still counts once.
        await diner.Till.SendAsync(new SavePlace(tandoor with { HasScreen = true }));
        await OrderAsync(StaffRole.Operator, 50, 10);
        await OrderAsync(StaffRole.Manager, 60, 4);
        diner.Site.Role = StaffRole.Owner;
        diner.Site.Time.Now += TimeSpan.FromDays(7);
        Assert.Equal(["Sana 10 of 50", "Hamza 4 of 60"], (await RunAsync(diner, "restaurant.cancelled-by-waiter", 1)).Select(Describe).Order().Reverse());

        // 10 of 50 against 4 of 60 is three times as many, but it could still be chance.
        Assert.Empty(await AskAsync(diner, 1));
        diner.Site.Time.Now -= TimeSpan.FromDays(7);
        await OrderAsync(StaffRole.Operator, 10, 10);
        diner.Site.Role = StaffRole.Owner;
        diner.Site.Time.Now += TimeSpan.FromDays(7);
        Assert.Equal(
            new Finding("restaurant.often-cancelled", FindingTone.Notice, "Sana", ColumnKind.Quantity, 20, 4, "restaurant.cancelled-by-waiter"), Assert.Single(await AskAsync(diner, 1)));

        async Task OrderAsync(StaffRole waiter, int orders, int cancelled)
        {
            for (var i = 0; i < orders; i++)
            {
                diner.Site.Role = waiter;
                var order = diner.Order(diner.One, Diner.Line(diner.Karahi, diner.Half), Diner.Line(diner.Naan, diner.Plain));
                await diner.Till.SendAsync(new PlaceOrder(order));
                diner.Site.Role = StaffRole.Manager;
                if (i < cancelled) await diner.Till.SendAsync(new ChangeFulfilment(order.OrderId, FulfilmentStatus.Cancelled, null, "Guest left"));
            }
        }

        string Describe(IReadOnlyList<object?> row) => $"{((Guid)row[0]! == diner.Site.Staff[StaffRole.Operator] ? "Sana" : "Hamza")} {row[2]:0} of {row[1]:0}";
    }

    /// <summary>The same number of bills each day, so that periods can be compared and nothing else stands out.</summary>
    private static Task SellAsync(Diner diner, int days) => new SoldWeeks(diner.Till).SellAsync(First, First.AddDays(days - 1), diner.Karahi, 20, 20);

    /// <summary>Orders for both places that take so many minutes, while the clock of the site stands still for all others.</summary>
    private static async Task CookAsync(Diner diner, int orders, int kitchen, int? tandoor = null)
    {
        var start = diner.Site.Time.Now;
        var places = (await diner.Site.AskAsync(new ListPlaces())).ToDictionary(p => p.Name, p => p.PlaceId);
        for (var i = 0; i < orders; i++)
        {
            await diner.Till.SendAsync(new PlaceOrder(diner.Order(diner.One, Diner.Line(diner.Karahi, diner.Half), Diner.Line(diner.Naan, diner.Plain))));
            foreach (var (place, minutes) in new[] { ("Kitchen", (int?)kitchen), ("Tandoor", tandoor) })
            {
                if (minutes is not { } time) continue;
                var ticket = (await diner.Site.AskAsync(new ListKitchenTickets(places[place]))).Last(t => t.DoneAt is null);
                diner.Site.Time.Now = start.AddMinutes(time);
                await diner.Till.SendAsync(new FinishKitchenTicket(ticket.Number, true));
                diner.Site.Time.Now = start;
            }
        }
    }

    /// <summary>What the restaurant adds to the findings of the engine.</summary>
    private static async Task<IReadOnlyList<Finding>> AskAsync(Diner diner, int weeks) =>
        [.. (await diner.Site.AskAsync(new ReadFindings(diner.Site.Site, weeks, null))).Findings.Where(f => f.Name.StartsWith("restaurant.", StringComparison.Ordinal))];

    private static async Task<IReadOnlyList<IReadOnlyList<object?>>> RunAsync(Diner diner, string report, int weeks)
    {
        var last = (await diner.Site.AskAsync(new ReadFindings(diner.Site.Site, weeks, null))).To;
        return (await diner.Site.AskAsync(new RunReport(report, [diner.Site.Site], last.AddDays(1 - (weeks * 7)), last))).Rows;
    }
}
