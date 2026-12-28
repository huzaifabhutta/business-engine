using Engine.Contracts.Customers;
using Engine.Contracts.Events;
using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Tickets;
using Engine.Runtime.Items;
using Engine.Storage.Tests.Commands;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Queries;

/// <summary>What counters, tablets and other screens ask.</summary>
public sealed class ScreenQueryTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task The_item_with_exactly_this_code_comes_first(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        foreach (var item in new[] { Sample.Item("112", "Apple"), Sample.Item("12", "Zebra"), Sample.Item("512", "Banana") }) await till.SendAsync(new SaveItem(item));

        Assert.Equal(["Zebra", "Apple", "Banana"], (await till.Site.AskAsync(new FindItems(" 12 "))).Select(i => i.Name));
        Assert.Equal("250.5 False piece", (await till.Site.AskAsync(new FindItems("zeb"))).Select(i => $"{i.Price} {i.IncludesTax} {i.Unit}").Single());
        Assert.Empty(await till.Site.AskAsync(new FindItems(" ")));
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_item_that_is_no_longer_sold_is_not_found_by_its_code(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        await till.SendAsync(new SaveItem(Sample.Item("77", "Old") with { IsActive = false }));
        Assert.Empty(await till.Site.AskAsync(new FindItems("77")));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Every_item_that_is_sold_is_listed_by_name(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        await till.SendAsync(new SaveItem(Sample.Item("77", "Old") with { IsActive = false }));
        await till.SendAsync(new SaveItem(Sample.Item("1", "Middle")));
        Assert.Equal(["Large", "Middle", "Small"], (await till.Site.AskAsync(new ListItems())).Select(i => i.Name));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Contacts_are_found_by_name_or_phone_but_never_all_at_once(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        till.Site.Role = StaffRole.Operator;
        for (var i = 0; i < 25; i++) await till.SendAsync(new SaveContact(Guid.NewGuid(), $"Regular {i:00}", $"0321 55500{i:00}"));

        Assert.Equal("Bilal 0300 0000000", (await till.Site.AskAsync(new FindContacts("bil 0300"))).Select(c => $"{c.Name} {c.Phone}").Single());
        Assert.Equal("Regular 07", (await till.Site.AskAsync(new FindContacts("5550007"))).Single().Name);
        Assert.Equal(20, (await till.Site.AskAsync(new FindContacts("regular"))).Count);
        foreach (var tooLittle in new[] { "", "03", "%%%", "b l" }) Assert.Empty(await till.Site.AskAsync(new FindContacts(tooLittle)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Open_orders_are_listed_until_they_are_paid_or_cancelled(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        till.Site.Role = StaffRole.Operator;
        var (paid, cancelled, open) = (OrderTests.Draft(till), OrderTests.Draft(till), OrderTests.Draft(till));
        foreach (var order in new[] { paid, cancelled, open }) await till.SendAsync(new PlaceOrder(order));
        await till.SendAsync(new CompleteSale(OrderTests.Sale(paid, Till.Pay(PaymentMethod.Cash, 2_088))));
        await till.SendAsync(new ChangeFulfilment(cancelled.OrderId, FulfilmentStatus.Cancelled, null, "Customer left"));

        var listed = Assert.Single(await till.Site.AskAsync(new ListOpenOrders()));
        Assert.Equal((open.OrderId, FulfilmentStatus.Accepted, 1), (listed.Content.OrderId, listed.Status, listed.Version));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Waiting_tickets_can_be_listed_for_one_place(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var front = await till.SendAsync(new QueueTicket("front", "Order 1", [new TicketLine(1, "Tea", null)]));
        till.Site.Time.Now += TimeSpan.FromSeconds(1);
        var back = await till.SendAsync(new QueueTicket("back", "Order 2", [new TicketLine(1, "Tea", null)]));

        Assert.Equal([front, back], (await till.Site.AskAsync(new ListWaitingTickets(null))).Select(t => t.TicketId));
        Assert.Equal([back], (await till.Site.AskAsync(new ListWaitingTickets("back"))).Select(t => t.TicketId));
        await till.SendAsync(new MarkTicket(back, TicketState.Printed));
        Assert.Empty(await till.Site.AskAsync(new ListWaitingTickets("back")));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Changes_are_listed_in_order_and_at_most_200_at_once(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var start = await till.Site.AskAsync(new ListChanges(null));
        Assert.Empty(start.Changes);

        var ticket = await till.SendAsync(new QueueTicket("front", "Order 1", [new TicketLine(1, "Tea", null)]));
        await till.SendAsync(new MarkTicket(ticket, TicketState.Printed));
        var changes = await till.Site.AskAsync(new ListChanges(start.Latest));
        Assert.Equal([new(start.Latest + 1, "ticket.queued"), new(start.Latest + 2, "ticket.marked")], changes.Changes);
        Assert.Equal((start.NodeId, start.Latest + 2), (changes.NodeId, changes.Latest));

        for (var i = 0; i < 201; i++) await till.SendAsync(new SaveItem(till.Small));
        var many = await till.Site.AskAsync(new ListChanges(changes.Latest));
        Assert.Equal((200, changes.Latest + 201), (many.Changes.Count, many.Latest));
        Assert.Equal(changes.Latest + 201, Assert.Single((await till.Site.AskAsync(new ListChanges(many.Changes[^1].Sequence))).Changes).Sequence);
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_change_that_forgets_its_event_is_not_saved(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        till.Site.Use(new SilentCommandHandler());
        var fault = await Assert.ThrowsAsync<InvalidOperationException>(() => till.SendAsync(new SilentCommand()));
        Assert.Equal("SilentCommandHandler wrote no event.", fault.Message);
        Assert.Equal(0, await till.Site.Raw.ReadAsync<long>("SELECT COUNT(*) FROM counters WHERE name = 'silent'"));
    }
}
