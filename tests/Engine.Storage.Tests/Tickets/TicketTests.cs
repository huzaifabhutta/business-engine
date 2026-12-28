using Engine.Contracts.Commands;
using Engine.Contracts.Tickets;
using Engine.Runtime.Commands;
using Engine.Runtime.Storage;
using Engine.Runtime.Tickets;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Tickets;

public sealed class TicketTests(PostgresServer server)
{
    private static readonly QueueTicket Slip = new("back room", "Order 7", [new TicketLine(2, "چائے", "no sugar"), new TicketLine(null, "Hurry", null)]);

    [Theory]
    [OnEachDatabase]
    public async Task Tickets_wait_until_they_are_printed_also_after_a_restart(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var first = await till.SendAsync(new QueueTicket("front", "Order 6", [new TicketLine(1, "Tea", null)]));
        till.Site.Time.Now += TimeSpan.FromSeconds(1);
        var second = await till.SendAsync(Slip);

        var waiting = await WaitingAsync(till, restarted: true);
        Assert.Equal([first, second], waiting.Select(t => t.TicketId));
        Assert.Equal((Slip.Destination, Slip.Title, false), (waiting[1].Content.Destination, waiting[1].Content.Title, waiting[1].IsReprint));
        Assert.Equal(Slip.Lines, waiting[1].Content.Lines);

        await till.SendAsync(new MarkTicket(first, TicketState.Printed));
        await till.SendAsync(new MarkTicket(second, TicketState.MayHavePrinted));
        Assert.Equal((second, true), (await WaitingAsync(till, restarted: true)).Select(t => (t.TicketId, t.IsReprint)).Single());

        await till.SendAsync(new MarkTicket(second, TicketState.Printed));
        Assert.Empty(await WaitingAsync(till, restarted: false));
        Assert.Equal("ticket.state-impossible", await till.RefusalAsync(new MarkTicket(second, TicketState.Waiting)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_ticket_disappears_when_the_change_that_caused_it_fails(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        till.Site.Use(new TicketThenFailureHandler());
        await Assert.ThrowsAsync<InvalidOperationException>(() => till.SendAsync(new TicketThenFailure()));
        Assert.Empty(await WaitingAsync(till, restarted: false));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Wrong_tickets_are_refused(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        Assert.Equal("ticket.empty", await till.RefusalAsync(Slip with { Lines = [] }));
        Assert.Equal("ticket.destination-missing", await till.RefusalAsync(Slip with { Destination = "" }));
        Assert.Equal("ticket.unknown", await till.RefusalAsync(new MarkTicket(Guid.NewGuid(), TicketState.Printed)));
    }

    private static async Task<IReadOnlyList<Ticket>> WaitingAsync(Till till, bool restarted)
    {
        var database = restarted ? TestSite.On(till.Site.Raw).Database : till.Site.Database;
        await using var transaction = await database.BeginAsync(till.Site.Business, till.Site.Site, CancellationToken.None);
        return await transaction.Tickets.ReadWaitingAsync(CancellationToken.None);
    }

    private sealed record TicketThenFailure : ICommand<bool>;

    private sealed class TicketThenFailureHandler : OpenCommandHandler<TicketThenFailure, bool>
    {
        protected override async Task<bool> HandleAsync(
            TicketThenFailure command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
        {
            await transaction.Tickets.SaveAsync(new Ticket(Guid.NewGuid(), Slip, TicketState.Waiting, DateTimeOffset.UnixEpoch, context.UserId), cancel);
            throw new InvalidOperationException("Failed on purpose.");
        }
    }
}
