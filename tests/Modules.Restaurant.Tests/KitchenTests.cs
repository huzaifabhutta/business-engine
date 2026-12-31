using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Contracts.Jobs;
using Engine.Contracts.Orders;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Engine.Runtime.Commands;
using Engine.Runtime.Jobs;
using Engine.Runtime.Json;
using Engine.Runtime.Orders;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Modules.Restaurant;
using Microsoft.Data.Sqlite;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Orders;

namespace Modules.Restaurant.Tests;

/// <summary>The kitchen has a screen and a printer. The tandoor only has a printer.</summary>
public sealed class KitchenTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task Each_place_gets_one_ticket_with_only_its_own_dishes(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var (kitchen, _) = await diner.OpenKitchensAsync();
        var karahi = Diner.Line(diner.Karahi, diner.Full, 1, diner.Spicy) with { Name = "Karahi, Full, Very spicy" };
        var order = diner.Order(diner.One, karahi, Diner.Line(diner.Karahi, diner.Half, 2), Diner.Line(diner.Naan, diner.Plain, 6));
        await diner.Till.SendAsync(new PlaceOrder(order));

        var ticket = Assert.Single(await diner.Site.AskAsync(new ListKitchenTickets(kitchen.PlaceId)));
        Assert.Equal((1, order.OrderId, TicketKind.New, new Guests(Channels.DineIn, "1", null)), (ticket.Number, ticket.OrderId, ticket.Kind, ticket.Guests));
        Assert.Equal((diner.Site.User, diner.Site.Time.Now, null), (ticket.WaiterId, ticket.SentAt, ticket.DoneAt));
        Assert.Equal(new HashSet<TicketLine> { new(1, "Karahi, Full, Very spicy", null, diner.Karahi.ItemId), new(2, "Chicken Karahi", null, diner.Karahi.ItemId) }, [.. ticket.Lines]);
        Assert.Equal(["Kitchen: Table 1: 1 Karahi, Full, Very spicy + 2 Chicken Karahi", "Tandoor: Table 1: 6 Naan"], await PrintedAsync(diner));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Sending_again_only_sends_what_is_new(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        await diner.OpenKitchensAsync();
        var (karahi, naan) = (Diner.Line(diner.Karahi, diner.Full), Diner.Line(diner.Naan, diner.Plain, 2));
        var order = diner.Order(diner.One, karahi, naan);
        await diner.Till.SendAsync(new PlaceOrder(order));
        await PrintedAsync(diner);

        await diner.Till.SendAsync(new ChangeOrder(order, 1));
        await diner.Till.SendAsync(new ChangeFulfilment(order.OrderId, FulfilmentStatus.Ready, null, null));
        Assert.Empty(await PrintedAsync(diner));

        await diner.Till.SendAsync(new ChangeOrder(order with { Lines = [karahi, naan with { Quantity = 5 }, Diner.Line(diner.Naan, diner.Plain)] }, 3));
        Assert.Equal(["Tandoor: Table 1: 1 Naan + 3 Naan"], await PrintedAsync(diner));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Taking_off_a_sent_dish_needs_a_manager_and_a_reason_and_the_kitchen_is_told(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var (kitchen, _) = await diner.OpenKitchensAsync();
        var (karahi, naan) = (Diner.Line(diner.Karahi, diner.Full, 3), Diner.Line(diner.Naan, diner.Plain, 2));
        var order = diner.Order(diner.One, karahi, naan);
        await diner.Till.SendAsync(new PlaceOrder(order));
        await PrintedAsync(diner);

        var fewer = new ChangeOrder(order with { Lines = [karahi with { Quantity = 1 }, naan] }, 1);
        Assert.Equal("permission.missing", await diner.Till.RefusalAsync(fewer with { Reason = "Guest left" }));
        diner.Site.Role = StaffRole.Manager;
        Assert.Equal("order.reason-missing", await diner.Till.RefusalAsync(fewer));
        Assert.Empty(await PrintedAsync(diner));

        await diner.Till.SendAsync(fewer with { Reason = "Guest left" });
        Assert.Equal(["Kitchen: CANCELLED · منسوخ: Table 1: 2 Chicken Karahi"], await PrintedAsync(diner));
        var tickets = await diner.Site.AskAsync(new ListKitchenTickets(kitchen.PlaceId));
        Assert.Equal([(1, TicketKind.New, 3m), (2, TicketKind.Cancelled, 2m)], tickets.Select(t => (t.Number, t.Kind, t.Lines.Single().Quantity)));

        await diner.Till.SendAsync(new ChangeFulfilment(order.OrderId, FulfilmentStatus.Cancelled, null, "Fire alarm"));
        Assert.Equal(
            ["Kitchen: CANCELLED · منسوخ: Table 1: 1 Chicken Karahi", "Tandoor: CANCELLED · منسوخ: Table 1: 2 Naan"], await PrintedAsync(diner));
        var days = new ReportRequest(diner.Site.Business, [diner.Site.Site], new DateOnly(2026, 1, 1), new DateOnly(2027, 12, 31));
        var report = await diner.Till.ReadAsync(t => t.Reports.ReadExceptionsAsync(days, CancellationToken.None));
        Assert.Equal([(3_600m, "Guest left"), (1_880m, "Fire alarm")], report.Where(e => e.Kind == ExceptionKind.Cancellation).Select(e => (e.Amount, e.Reason!)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Another_wish_for_a_sent_dish_cancels_it_and_sends_it_again(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        await diner.OpenKitchensAsync();
        var naan = Diner.Line(diner.Naan, diner.Plain, 2);
        var order = diner.Order(diner.One, naan);
        await diner.Till.SendAsync(new PlaceOrder(order));
        await PrintedAsync(diner);

        var noted = naan with { Attributes = new Dictionary<string, string> { [LineAttributes.Note] = "crisp" } };
        await diner.Till.SendAsync(new ChangeOrder(order with { Lines = [noted] }, 1));
        Assert.Equal(["Tandoor: CANCELLED · منسوخ: Table 1: 2 Naan", "Tandoor: Table 1: 2 Naan (crisp)"], await PrintedAsync(diner));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Dishes_follow_guests_who_move_or_join_another_table_without_being_cooked_again(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var (kitchen, _) = await diner.OpenKitchensAsync();
        var first = diner.Order(diner.One, Diner.Line(diner.Karahi, diner.Full));
        await diner.Till.SendAsync(new PlaceOrder(first));
        await PrintedAsync(diner);

        var moved = first with { Attributes = diner.Order(diner.Two).Attributes };
        await diner.Till.SendAsync(new ChangeOrder(moved, 1));
        Assert.Equal(["Kitchen: MOVED · منتقل: Table 1 → Table 2: 1 Chicken Karahi"], await PrintedAsync(diner));
        Assert.Equal("2", Assert.Single(await diner.Site.AskAsync(new ListKitchenTickets(kitchen.PlaceId))).Guests.Table);

        var second = diner.Order(diner.One, Diner.Line(diner.Karahi, diner.Half));
        await diner.Till.SendAsync(new PlaceOrder(second));
        await PrintedAsync(diner);
        await diner.Till.SendAsync(new JoinOrders(second.OrderId, 1, first.OrderId, 2));
        Assert.Equal(["Kitchen: MOVED · منتقل: Table 2 → Table 1: 1 Chicken Karahi"], await PrintedAsync(diner));

        var tickets = await diner.Site.AskAsync(new ListKitchenTickets(kitchen.PlaceId));
        Assert.Equal([(1, second.OrderId, "1"), (2, second.OrderId, "1")], tickets.Select(t => (t.Number, t.OrderId, t.Guests.Table!)));

        // What was sent for the first table still counts as sent.
        Assert.Equal("permission.missing", await diner.Till.RefusalAsync(new ChangeOrder(second, 2) { Reason = "Wrong" }));
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_order_is_cooked_only_after_it_was_accepted(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        await diner.OpenKitchensAsync();
        diner.Site.Use(new RequestOrderHandler());
        var order = diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain));
        await diner.Till.SendAsync(new RequestOrder(order));
        Assert.Empty(await PrintedAsync(diner));
        await diner.Till.SendAsync(new ChangeFulfilment(order.OrderId, FulfilmentStatus.Accepted, null, null));
        Assert.Equal(["Tandoor: Table 1: 1 Naan"], await PrintedAsync(diner));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_dish_is_cancelled_where_it_was_sent_even_if_its_place_changed_since(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var (kitchen, _) = await diner.OpenKitchensAsync();
        var naan = Diner.Line(diner.Naan, diner.Plain, 2);
        var order = diner.Order(diner.One, naan);
        await diner.Till.SendAsync(new PlaceOrder(order));
        await PrintedAsync(diner);

        diner.Site.Role = StaffRole.Manager;
        await diner.Till.SendAsync(new SavePlace(kitchen with { GroupIds = [diner.Main.GroupId, diner.Bread.GroupId] }));
        await diner.Till.SendAsync(new ChangeOrder(order with { Lines = [Diner.Line(diner.Naan, diner.Plain)] }, 1) { Reason = "Burnt" });
        Assert.Equal(["Tandoor: CANCELLED · منسوخ: Table 1: 2 Naan", "Kitchen: Table 1: 1 Naan"], await PrintedAsync(diner));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Dishes_without_a_place_are_free_to_change_and_tell_nobody(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var order = diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain, 2), Diner.Line(diner.Karahi, diner.Full));
        await diner.Till.SendAsync(new PlaceOrder(order));
        await diner.Till.SendAsync(new ChangeOrder(order with { Lines = [order.Lines[0]] }, 1));
        Assert.Empty(await PrintedAsync(diner));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Tickets_wait_for_the_printer_after_a_restart_and_a_possible_repeat_is_marked(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        await diner.OpenKitchensAsync();
        await diner.Till.SendAsync(new PlaceOrder(diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain))));

        var job = await AfterRestartAsync();
        Assert.Equal((JobState.Waiting, "Tandoor", "Table 1", false), (job.State, job.Content.Destination, job.Content.Title, job.IsReprint));
        await diner.Till.SendAsync(new MarkJob(job.JobId, JobState.MayHavePrinted));
        Assert.Equal((job.JobId, true), ((await AfterRestartAsync()).JobId, (await AfterRestartAsync()).IsReprint));

        async Task<Job> AfterRestartAsync()
        {
            await using var transaction = await TestSite.On(diner.Site.Raw).Database.BeginAsync(diner.Site.Business, diner.Site.Site, CancellationToken.None);
            return Assert.Single(await transaction.Jobs.ReadWaitingAsync(default, CancellationToken.None));
        }
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_finished_ticket_leaves_the_screen_and_can_be_brought_back(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var (kitchen, _) = await diner.OpenKitchensAsync();
        foreach (var table in new[] { diner.One, diner.Two })
            await diner.Till.SendAsync(new PlaceOrder(diner.Order(table, Diner.Line(diner.Karahi, diner.Full))));

        await diner.Till.SendAsync(new FinishKitchenTicket(1, true));
        Assert.Equal([(2, null), (1, diner.Site.Time.Now)], await StatesAsync());
        await diner.Till.SendAsync(new FinishKitchenTicket(1, false));
        Assert.Equal([(1, null), (2, null)], await StatesAsync());
        Assert.Equal("restaurant.ticket-unknown", await diner.Till.RefusalAsync(new FinishKitchenTicket(3, true)));

        async Task<IEnumerable<(long, DateTimeOffset?)>> StatesAsync() =>
            (await diner.Site.AskAsync(new ListKitchenTickets(kitchen.PlaceId))).Select(t => (t.Number, t.DoneAt));
    }

    /// <summary>A screen asks after every order. Reading all tickets of the past each time would make it slower every day.</summary>
    [Fact]
    public async Task A_kitchen_screen_never_reads_the_tickets_of_the_past()
    {
        await using var diner = await Diner.OpenAsync(DatabaseKind.Sqlite, server);
        await using var connection = new SqliteConnection(diner.Site.Raw.AppConnection);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        foreach (var query in new[] { TicketStore.OpenTickets, TicketStore.FinishedTickets, TicketStore.UnservedTickets })
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"EXPLAIN QUERY PLAN {query}";
            foreach (var name in new[] { "@business", "@site", "@place", "@most", "@since" }) command.Parameters.AddWithValue(name, 1);
            await using var plan = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
            Assert.True(await plan.ReadAsync(TestContext.Current.CancellationToken));
            Assert.Matches(@"USING INDEX restaurant_tickets_((open|done) \(business_id=\? AND site_id=\? AND place_id=\?|unserved \(business_id=\? AND site_id=\? AND done_at>\?)", plan.GetString(3));
        }
    }

    /// <summary>Reads what the printers would print, as "place: title: dishes", and empties the queue.</summary>
    private static async Task<IReadOnlyList<string>> PrintedAsync(Diner diner)
    {
        var jobs = await diner.Site.AskAsync(new ListWaitingJobs(null));
        foreach (var job in jobs) await diner.Till.SendAsync(new MarkJob(job.JobId, JobState.Printed));
        return [.. jobs.Select(j => $"{j.Content.Destination}: {j.Content.Title}: {string.Join(" + ", j.Content.Lines.Select(Text).Order(StringComparer.Ordinal))}")];

        static string Text(JobLine line) => $"{line.Quantity:0.###} {line.Text}{(line.Note is null ? string.Empty : $" ({line.Note})")}";
    }

    /// <summary>Until guests can order themselves (plan 027), only this test makes such an order.</summary>
    private sealed record RequestOrder(OrderDraft Order) : ICommand<Guid>;

    private sealed class RequestOrderHandler : CommandHandler<RequestOrder, Guid>
    {
        public override string Permission => EnginePermissions.Sell;

        protected override async Task<Guid> HandleAsync(RequestOrder command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
        {
            var order = new Order(command.Order, FulfilmentStatus.Requested, null, null, 1, moment.Time);
            await transaction.Orders.SaveAsync(order, cancel);
            await transaction.Events.AddAsync(new NewEvent("order.placed", 1, moment.BusinessDate, JsonSerializer.Serialize(order, EngineJson.Options)), cancel);
            await transaction.Audit.AddAsync(moment.Context, "order.placed", command.Order.OrderId, new { }, cancel);
            return command.Order.OrderId;
        }
    }
}
