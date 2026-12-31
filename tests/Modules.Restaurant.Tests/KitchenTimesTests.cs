using Engine.Contracts.Orders;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Modules.Restaurant;
using Modules.Restaurant.Kitchen;

namespace Modules.Restaurant.Tests;

/// <summary>The kitchen has a screen. The tandoor has only a printer, so nobody marks anything as done there.</summary>
public sealed class KitchenTimesTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task A_kitchen_shows_how_long_it_usually_needs_and_one_forgotten_order_hardly_matters(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var (kitchen, _) = await diner.OpenKitchensAsync();
        Assert.Empty((await RunAsync(diner, Today)).Rows);

        // One of ten was forgotten for five hours. An average would say 42 minutes.
        foreach (var minutes in new[] { 14m, 9, 11.26m, 300, 20, 8, 13, 12, 10, 17 }) await CookAsync(diner, minutes);
        Assert.Equal([("Kitchen", 10m, 12m, 20m, 0m)], Read(await RunAsync(diner, Today)));
        Assert.All((await RunAsync(diner, Today)).Rows, r => Assert.Equal(5, r.Count));
        Assert.Equal([ColumnKind.Text, ColumnKind.Quantity, ColumnKind.Minutes, ColumnKind.Minutes, ColumnKind.Quantity], (await RunAsync(diner, Today)).Columns.Select(c => c.Kind));

        // Parts of a minute are kept, and what nobody marked is counted apart.
        await CookAsync(diner, 11.26m);
        await CookAsync(diner, 11.26m);
        await CookAsync(diner, null);
        Assert.Equal([("Kitchen", 12m, 11.3m, 20m, 1m)], Read(await RunAsync(diner, Today)));

        // A cancelled dish is no work, even if someone wipes it off the screen at once.
        var order = diner.Order(diner.Two, Diner.Line(diner.Karahi, diner.Full));
        await diner.Till.SendAsync(new PlaceOrder(order));
        diner.Site.Role = StaffRole.Manager;
        await diner.Till.SendAsync(new ChangeFulfilment(order.OrderId, FulfilmentStatus.Cancelled, null, "Guest left"));
        foreach (var ticket in (await diner.Site.AskAsync(new ListKitchenTickets(kitchen.PlaceId))).Where(t => t.OrderId == order.OrderId && t.Kind == TicketKind.Cancelled))
            await diner.Till.SendAsync(new FinishKitchenTicket(ticket.Number, true));
        Assert.Equal([("Kitchen", 12m, 11.3m, 20m, 2m)], Read(await RunAsync(diner, Today)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task What_is_cooked_after_midnight_counts_for_the_evening_before(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        await diner.OpenKitchensAsync();

        // One in the morning in Lahore, and ten hours later.
        diner.Site.Time.Now = new DateTimeOffset(2026, 12, 28, 20, 0, 0, TimeSpan.Zero);
        await CookAsync(diner, 25);
        diner.Site.Time.Now += TimeSpan.FromHours(10);
        await CookAsync(diner, 5);
        Assert.Equal([("Kitchen", 1m, 25m, 25m, 0m)], Read(await RunAsync(diner, Today)));
        Assert.Equal([("Kitchen", 1m, 5m, 5m, 0m)], Read(await RunAsync(diner, Today.AddDays(1))));
        Assert.Empty((await RunAsync(diner, Today.AddDays(2))).Rows);
    }

    /// <summary>An order that takes so many minutes, while the clock of the site stands still for all others.</summary>
    private static async Task CookAsync(Diner diner, decimal? minutes)
    {
        var start = diner.Site.Time.Now;
        await diner.Till.SendAsync(new PlaceOrder(diner.Order(diner.One, Diner.Line(diner.Karahi, diner.Half))));
        var kitchen = (await diner.Site.AskAsync(new ListPlaces())).Single(p => p.HasScreen);
        if (minutes is { } time)
        {
            var ticket = (await diner.Site.AskAsync(new ListKitchenTickets(kitchen.PlaceId))).Last(t => t.DoneAt is null);
            diner.Site.Time.Now = start.AddSeconds((double)(time * 60));
            await diner.Till.SendAsync(new FinishKitchenTicket(ticket.Number, true));
            diner.Site.Time.Now = start;
        }
    }

    private static IEnumerable<(string, decimal, decimal, decimal, decimal)> Read(ReportTable table) =>
        table.Rows.Select(r => ((string)r[0]!, (decimal)r[1]!, (decimal)r[2]!, (decimal)r[3]!, (decimal)r[4]!));

    private static async Task<ReportTable> RunAsync(Diner diner, DateOnly date)
    {
        var role = diner.Site.Role;
        diner.Site.Role = StaffRole.Manager;
        var table = await diner.Site.AskAsync(new RunReport("restaurant.kitchen-times", [diner.Site.Site], date, date));
        diner.Site.Role = role;
        return table;
    }
}
