using Engine.Contracts.Commands;
using Engine.Contracts.Jobs;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Runtime.Queries;
using Engine.Runtime.Requests;
using Engine.Runtime.Settings;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;
using Modules.SelfOrdering;
using Modules.SelfOrdering.Spots;

namespace Engine.Storage.Tests.Modules.Restaurant;

/// <summary>A restaurant that does without tables, without kitchen screens, or without orders from phones.</summary>
public sealed class RestaurantPartTests(PostgresServer server)
{
    private static readonly Fulfilment AtOnce = new(FulfilmentMethod.Immediate, null, null, null);

    [Theory]
    [OnEachDatabase]
    public async Task Without_table_service_an_order_to_eat_in_needs_no_table_and_nothing_mentions_tables(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var before = await SellAsync(diner, diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain)));
        Assert.Equal(["Table"], before.Notes.Select(n => n.Label));
        var rooms = await diner.Site.AskAsync(new ListTables());
        await SwitchAsync(diner, RestaurantModule.TableService, false);

        Assert.Equal("module.off", await RefusalAsync(() => diner.Site.AskAsync(new ListTables())));
        Assert.Equal("module.off", await diner.Till.RefusalAsync(new PlaceOrder(diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain)))));
        Assert.Empty((await SellAsync(diner, WithoutTable(diner))).Notes);
        diner.Site.Role = StaffRole.Owner;
        Assert.Equal("module.off", await diner.Till.RefusalAsync(new SaveTable(diner.One with { Name = "9" })));
        Assert.Equal(
            ["restaurant.cancelled-by-waiter", "restaurant.kitchen-times", "restaurant.profit-by-dish", "restaurant.sales-by-dish", "restaurant.sales-by-waiter"],
            await ReportsAsync(diner));

        // The rooms are there again as they were, and an order needs a table again.
        await SwitchAsync(diner, RestaurantModule.TableService, true);
        Assert.Equivalent(rooms, await diner.Site.AskAsync(new ListTables()), strict: true);
        Assert.Equal("Select a table.", await diner.ReasonAsync(WithoutTable(diner)));
        Assert.Contains("restaurant.sales-by-table", await ReportsAsync(diner));
    }

    [Fact]
    public async Task Table_service_stays_on_while_guests_sit_at_a_table_and_the_tables_are_named()
    {
        await using var diner = await Diner.OpenAsync(DatabaseKind.Sqlite, server);
        var takeaway = WithoutTable(diner, Channels.Takeaway);
        await diner.Till.SendAsync(new PlaceOrder(diner.Order(diner.Two, Diner.Line(diner.Naan, diner.Plain))));
        await diner.Till.SendAsync(new PlaceOrder(takeaway));
        await diner.Till.SendAsync(new PlaceOrder(diner.Order(diner.One, Diner.Line(diner.Karahi, diner.Full))));
        diner.Site.Role = StaffRole.Owner;
        Assert.Equal("module.in-use", await diner.Till.RefusalAsync(new SwitchPart(RestaurantModule.TableService, false)));
        Assert.Equal(["1", "2"], (await FindAsync(diner, RestaurantModule.TableService)).StillOpen);

        // A takeaway order is not in the way.
        foreach (var order in (await diner.Site.AskAsync(new ListOpenOrders())).Where(o => o.Content.Attributes?.ContainsKey(OrderAttributes.Table) == true))
            await diner.Till.SendAsync(new ChangeFulfilment(order.Content.OrderId, FulfilmentStatus.Cancelled, null, "Guests left"));
        await SwitchAsync(diner, RestaurantModule.TableService, false);
        Assert.Single(await diner.Site.AskAsync(new ListOpenOrders()));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Without_kitchen_screens_every_station_prints_and_no_ticket_waits_for_a_screen(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var (kitchen, _) = await diner.OpenKitchensAsync();
        diner.Site.Role = StaffRole.Owner;
        await diner.Till.SendAsync(new SavePlace(kitchen with { HasPrinter = false }));
        await SwitchAsync(diner, RestaurantModule.KitchenDisplay, false);

        var order = diner.Order(diner.One, Diner.Line(diner.Karahi, diner.Full), Diner.Line(diner.Naan, diner.Plain));
        await diner.Till.SendAsync(new PlaceOrder(order));
        Assert.Equal(["Kitchen: Table 1", "Tandoor: Table 1"], await PrintedAsync(diner));
        await diner.Till.SendAsync(new ChangeOrder(order with { Attributes = new Dictionary<string, string>(order.Attributes!) { [OrderAttributes.Table] = $"{diner.Two.TableId}" } }, 1));
        Assert.Equal(["Kitchen: MOVED · منتقل: Table 1 → Table 2", "Tandoor: MOVED · منتقل: Table 1 → Table 2"], await PrintedAsync(diner));

        Assert.Equal("module.off", await RefusalAsync(() => diner.Site.AskAsync(new ListKitchenTickets(kitchen.PlaceId))));
        Assert.Equal("module.off", await diner.Till.RefusalAsync(new FinishKitchenTicket(1, true)));
        Assert.Equal(
            ["restaurant.profit-by-dish", "restaurant.sales-by-dish", "restaurant.sales-by-table", "restaurant.sales-by-waiter"], await ReportsAsync(diner));

        // What was sent meanwhile is on paper, so the screens begin empty, and the station is as it was.
        await SwitchAsync(diner, RestaurantModule.KitchenDisplay, true);
        Assert.Empty(await diner.Site.AskAsync(new ListKitchenTickets(kitchen.PlaceId)));
        Assert.Equal((true, false), (await diner.Site.AskAsync(new ListPlaces())).Where(p => p.PlaceId == kitchen.PlaceId).Select(p => (p.HasScreen, p.HasPrinter)).Single());
    }

    [Fact]
    public async Task Kitchen_screens_stay_on_until_todays_tickets_are_done_and_old_ones_do_not_count()
    {
        await using var diner = await Diner.OpenAsync(DatabaseKind.Sqlite, server);
        var (kitchen, _) = await diner.OpenKitchensAsync();
        await diner.Till.SendAsync(new PlaceOrder(diner.Order(diner.One, Diner.Line(diner.Karahi, diner.Full))));
        diner.Site.Role = StaffRole.Owner;
        Assert.Equal(["1"], (await FindAsync(diner, RestaurantModule.KitchenDisplay)).StillOpen);
        Assert.Equal("module.in-use", await diner.Till.RefusalAsync(new SwitchPart(RestaurantModule.KitchenDisplay, false)));

        // Nobody looks at the ticket of yesterday any more. A kitchen that never marks one can still leave the screens.
        diner.Site.Time.Now += TimeSpan.FromDays(1);
        await diner.Till.SendAsync(new PlaceOrder(diner.Order(diner.Two, Diner.Line(diner.Karahi, diner.Half))));
        Assert.Equal(["2"], (await FindAsync(diner, RestaurantModule.KitchenDisplay)).StillOpen);
        await diner.Till.SendAsync(new FinishKitchenTicket(2, true));
        await SwitchAsync(diner, RestaurantModule.KitchenDisplay, false);
        await SwitchAsync(diner, RestaurantModule.KitchenDisplay, true);
        Assert.Equal(new long[] { 1, 2 }, (await diner.Site.AskAsync(new ListKitchenTickets(kitchen.PlaceId))).Select(t => t.Number).Order());
    }

    [Fact]
    public async Task A_code_of_a_table_opens_nothing_while_there_is_no_table_service_and_works_again_afterwards()
    {
        await using var diner = await Diner.OpenAsync(DatabaseKind.Sqlite, server, new SelfOrderingModule());
        diner.Site.Role = StaffRole.Owner;
        var table = await diner.Till.SendAsync(new SaveSpot(new Spot(
            diner.One.TableId, "Table 1", Channels.DineIn, new Dictionary<string, string> { [OrderAttributes.Table] = $"{diner.One.TableId}" }, true)));
        var counter = await diner.Till.SendAsync(new SaveSpot(new Spot(Guid.NewGuid(), "Counter", Channels.Takeaway, new Dictionary<string, string>(), true)));
        await SwitchAsync(diner, RestaurantModule.TableService, false);
        Assert.Equal("selfordering.code-unknown", await RefusalAsync(() => OpenAsync(diner, table)));
        Assert.Equal("Counter", (await OpenAsync(diner, counter)).Name);
        await SwitchAsync(diner, RestaurantModule.TableService, true);
        Assert.Equal("Table 1", (await OpenAsync(diner, table)).Name);
    }

    [Fact]
    public async Task Orders_from_phones_stay_on_until_every_waiting_guest_has_an_answer()
    {
        await using var diner = await Diner.OpenAsync(DatabaseKind.Sqlite, server, new SelfOrderingModule());
        diner.Site.Role = StaffRole.Owner;
        var now = diner.Site.Time.Now;
        var asked = new ListedRequest(WithoutTable(diner, Channels.Takeaway), now, now + OrderRequest.AnswerWithin, IsAccepted: false);
        await diner.Till.SendAsync(new ReceiveRequests([asked]));
        var local = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById("Asia/Karachi"));
        Assert.Equal([$"{local:HH:mm}"], (await FindAsync(diner, SelfOrderingModule.ModuleName)).StillOpen);
        Assert.Equal("module.in-use", await diner.Till.RefusalAsync(new SwitchModule(SelfOrderingModule.ModuleName, false)));

        await diner.Till.SendAsync(new AnswerRequest(asked.Content.OrderId, false, "Closed"));
        await diner.Till.SendAsync(new SwitchModule(SelfOrderingModule.ModuleName, false));
    }

    private static OrderDraft WithoutTable(Diner diner, string channel = Channels.DineIn) =>
        new(Guid.NewGuid(), channel, [Diner.Line(diner.Naan, diner.Plain)], AtOnce, []);

    private static async Task<Receipt> SellAsync(Diner diner, OrderDraft order)
    {
        await diner.Till.SendAsync(new PlaceOrder(order));
        var sale = OrderTests.Sale(order, Till.Pay(PaymentMethod.Cash, 46.40m));
        await diner.Till.SendAsync(new CompleteSale(sale));
        return await diner.Till.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper));
    }

    /// <summary>An owner does it, and afterwards the same person as before goes on.</summary>
    private static async Task SwitchAsync(Diner diner, string part, bool isOn)
    {
        var role = diner.Site.Role;
        diner.Site.Role = StaffRole.Owner;
        await diner.Till.SendAsync(new SwitchPart(part, isOn));
        diner.Site.Role = role;
    }

    private static async Task<PartInfo> FindAsync(Diner diner, string name) => Assert.Single(await diner.Site.AskAsync(new ReadParts()), p => p.Name == name);

    private static async Task<IReadOnlyList<string>> ReportsAsync(Diner diner)
    {
        var role = diner.Site.Role;
        diner.Site.Role = StaffRole.Owner;
        var names = (await diner.Site.AskAsync(new ListReports())).Select(r => r.Name).Where(n => n.StartsWith("restaurant.", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToArray();
        diner.Site.Role = role;
        return names;
    }

    private static Task<Spot> OpenAsync(Diner diner, string code) =>
        new PublicQueries(diner.Site.Database, diner.Site.Time, diner.Site.Modules).AskAsync(new OpenSpot(code), diner.Site.Business, diner.Site.Site, TestContext.Current.CancellationToken);

    private static async Task<string> RefusalAsync(Func<Task> ask) => (await Assert.ThrowsAsync<CommandRefusedException>(ask)).Code;

    private static async Task<IReadOnlyList<string>> PrintedAsync(Diner diner)
    {
        var jobs = await diner.Site.AskAsync(new ListWaitingJobs(null));
        foreach (var job in jobs) await diner.Till.SendAsync(new MarkJob(job.JobId, JobState.Printed));
        return [.. jobs.Select(j => $"{j.Content.Destination}: {j.Content.Title}")];
    }
}
