using Engine.Contracts.Modules;
using Engine.Contracts.Sales;
using Engine.Contracts.Tickets;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Modules;

public sealed class ModuleTicketTests(PostgresServer server)
{
    private static readonly QueueTicket Slip = new("workshop", "Shorten sleeves", [new TicketLine(1, "Jacket", "2 cm")]);

    [Theory]
    [OnEachDatabase]
    public async Task A_module_queues_slips_together_with_the_change_that_caused_them(DatabaseKind kind)
    {
        var till = await OpenAsync(kind, context =>
        {
            context.Tickets.Add(Slip);
            context.Tickets.Add(Slip with { Title = "Second" });
        });
        await using var site = till.Site;
        await till.SendAsync(new CompleteSale(Paid(till.Example())));

        var waiting = await site.AskAsync(new ListWaitingTickets("workshop"));
        Assert.Equal(["Shorten sleeves", "Second"], waiting.Select(t => t.Content.Title));
        Assert.Equal(Slip.Lines, waiting[0].Content.Lines);
        Assert.Equal((TicketState.Waiting, 2), (waiting[0].State, waiting.Select(t => t.TicketId).Distinct().Count()));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_slip_disappears_when_the_module_or_the_change_fails(DatabaseKind kind)
    {
        var till = await OpenAsync(kind, context =>
        {
            context.Tickets.Add(Slip);
            throw new InvalidOperationException("Failed on purpose.");
        });
        await using var site = till.Site;
        var sale = till.Example();
        Assert.Equal("module.failed", await till.RefusalAsync(new CompleteSale(Paid(sale))));
        Assert.Empty(await site.AskAsync(new ListWaitingTickets(null)));
        Assert.Null(await till.DocumentAsync(sale.SaleId));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_slip_without_a_place_or_lines_stops_the_change(DatabaseKind kind)
    {
        var slip = Slip with { Lines = [] };
        var till = await OpenAsync(kind, context => context.Tickets.Add(slip));
        await using var site = till.Site;
        Assert.Equal("ticket.empty", await till.RefusalAsync(new CompleteSale(Paid(till.Example()))));
        slip = Slip with { Destination = " " };
        Assert.Equal("ticket.destination-missing", await till.RefusalAsync(new CompleteSale(Paid(till.Example()))));
    }

    /// <summary>1,900 and 16% tax.</summary>
    private static SaleDraft Paid(SaleDraft sale) => sale with { Payments = [Till.Pay(PaymentMethod.Cash, 2_204)] };

    private async Task<Till> OpenAsync(DatabaseKind kind, Action<ModuleContext> react)
    {
        var site = await TestSite.CreateAsync(kind, server);
        await site.InstallAsync(FakeModule.OnSale((context, _) =>
        {
            react(context);
            return Task.CompletedTask;
        }));
        return await Till.OpenAsync(site, "fake");
    }
}
