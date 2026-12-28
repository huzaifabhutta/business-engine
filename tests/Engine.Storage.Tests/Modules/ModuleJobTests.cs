using Engine.Contracts.Jobs;
using Engine.Contracts.Modules;
using Engine.Contracts.Sales;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Modules;

public sealed class ModuleJobTests(PostgresServer server)
{
    private static readonly QueueJob Example = new("workshop", "Shorten sleeves", [new JobLine(1, "Jacket", "2 cm")]);

    [Theory]
    [OnEachDatabase]
    public async Task A_module_queues_jobs_together_with_the_change_that_caused_them(DatabaseKind kind)
    {
        var till = await OpenAsync(kind, context =>
        {
            context.Jobs.Add(Example);
            context.Jobs.Add(Example with { Title = "Second" });
        });
        await using var site = till.Site;
        await till.SendAsync(new CompleteSale(Paid(till.Example())));

        var waiting = await site.AskAsync(new ListWaitingJobs("workshop"));
        Assert.Equal(["Shorten sleeves", "Second"], waiting.Select(t => t.Content.Title));
        Assert.Equal(Example.Lines, waiting[0].Content.Lines);
        Assert.Equal((JobState.Waiting, 2), (waiting[0].State, waiting.Select(t => t.JobId).Distinct().Count()));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_job_disappears_when_the_module_or_the_change_fails(DatabaseKind kind)
    {
        var till = await OpenAsync(kind, context =>
        {
            context.Jobs.Add(Example);
            throw new InvalidOperationException("Failed on purpose.");
        });
        await using var site = till.Site;
        var sale = till.Example();
        Assert.Equal("module.failed", await till.RefusalAsync(new CompleteSale(Paid(sale))));
        Assert.Empty(await site.AskAsync(new ListWaitingJobs(null)));
        Assert.Null(await till.DocumentAsync(sale.SaleId));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_job_without_a_place_or_lines_stops_the_change(DatabaseKind kind)
    {
        var job = Example with { Lines = [] };
        var till = await OpenAsync(kind, context => context.Jobs.Add(job));
        await using var site = till.Site;
        Assert.Equal("job.empty", await till.RefusalAsync(new CompleteSale(Paid(till.Example()))));
        job = Example with { Destination = " " };
        Assert.Equal("job.destination-missing", await till.RefusalAsync(new CompleteSale(Paid(till.Example()))));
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
