using System.Data.Common;
using System.Diagnostics;
using Engine.Contracts.Commands;
using Engine.Contracts.Orders;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Modules;

public sealed class ModuleLimitTests(PostgresServer server)
{
    private enum SlowBehaviour
    {
        Waits,
        IgnoresTheCancellation,
        BlocksItsThread,
    }

    private const string AddNote = "INSERT INTO fake_notes (business_id, note) VALUES (@business, 'x')";
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task A_module_that_fails_cancels_the_whole_command(DatabaseKind kind)
    {
        var isBroken = true;
        await using var till = await OpenAsync(kind, FakeModule.OnSale(async (context, cancel) =>
        {
            await context.Tables.ExecuteAsync(AddNote, cancel);
            if (isBroken) throw new FormatException("A mistake in the module.");
        }));
        await AssertNothingIsSavedAsync(till, "module.failed");

        isBroken = false;
        Assert.Equal("LHR-1-000001", (await SellAsync(till)).InvoiceNumber);
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_module_sees_the_open_orders_of_its_site_only_during_its_turn(DatabaseKind kind)
    {
        var seen = new List<int>();
        IOpenOrders? kept = null;
        await using var till = await OpenAsync(kind, FakeModule.OnSale(async (context, cancel) =>
        {
            kept = context.Orders;
            seen.Add((await context.Orders.ReadAsync(cancel)).Count);
        }));
        await SellAsync(till);
        await till.SendAsync(new PlaceOrder(OrderTests.Draft(till)));
        await SellAsync(till);
        Assert.Equal([0, 1], seen);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => kept!.ReadAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>All cases run at once, because each one only waits for the time limit.</summary>
    [Fact]
    public async Task A_module_that_takes_over_two_seconds_cancels_the_whole_command() => await Task.WhenAll(
        CheckSlowModuleAsync(DatabaseKind.Sqlite, SlowBehaviour.Waits), CheckSlowModuleAsync(DatabaseKind.Postgres, SlowBehaviour.Waits),
        CheckSlowModuleAsync(DatabaseKind.Sqlite, SlowBehaviour.IgnoresTheCancellation),
        CheckSlowModuleAsync(DatabaseKind.Postgres, SlowBehaviour.IgnoresTheCancellation),
        CheckSlowModuleAsync(DatabaseKind.Sqlite, SlowBehaviour.BlocksItsThread));

    [Fact]
    public async Task A_module_report_cannot_read_other_sites_than_were_allowed()
    {
        Func<ReportRequest, IReportReader, CancellationToken, Task<int>>[] questions =
        [
            async (request, reader, cancel) => await reader.ReadSalesAsync(request, cancel).CountAsync(cancel),
            async (request, reader, cancel) => (await reader.ReadPaymentsAsync(request, cancel)).Count,
            async (request, reader, cancel) => (await reader.ReadClosingsAsync(request, cancel)).Count,
            async (request, reader, cancel) => (await reader.ReadStockAsync(request, cancel)).Count,
            async (request, reader, cancel) => (await reader.ReadExceptionsAsync(request, cancel)).Count,
        ];
        foreach (var ask in questions)
        {
            await using var till = await OpenAsync(DatabaseKind.Sqlite, WithReport((request, reader, cancel) =>
                ask(request with { SiteIds = [.. request.SiteIds, Guid.NewGuid()] }, reader, cancel)));
            Assert.Equal("report.sites-exceeded", await ReportRefusalAsync(till, till.Site.Site));
        }
    }

    [Fact]
    public async Task A_module_report_obeys_the_permission_and_the_sites_of_the_person()
    {
        await using var till = await OpenAsync(DatabaseKind.Sqlite, WithReport((_, _, _) => Task.FromResult(0)));
        till.Site.Role = StaffRole.Operator;
        Assert.Equal("permission.missing", await ReportRefusalAsync(till, till.Site.Site));
        till.Site.Role = StaffRole.Manager;
        Assert.NotNull(await till.Site.AskAsync(Report(till.Site.Site)));
        Assert.Equal("permission.missing", await ReportRefusalAsync(till, Guid.NewGuid()));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_module_report_cannot_write_even_in_its_own_tables(DatabaseKind kind)
    {
        await using var till = await OpenAsync(kind, WithReport((_, reader, cancel) => reader.OwnTables.ExecuteAsync(AddNote, cancel)));
        await Assert.ThrowsAnyAsync<DbException>(() => till.Site.AskAsync(Report(till.Site.Site)));
        Assert.Equal(0, await till.Site.Raw.ReadAsync<long>("SELECT COUNT(*) FROM fake_notes"));
    }

    private async Task CheckSlowModuleAsync(DatabaseKind kind, SlowBehaviour behaviour)
    {
        var isSlow = true;
        var late = new TaskCompletionSource<Exception?>();
        await using var till = await OpenAsync(kind, FakeModule.OnSale(async (context, cancel) =>
        {
            await context.Tables.ExecuteAsync(AddNote, cancel);
            if (!isSlow) return;
            if (behaviour == SlowBehaviour.Waits) await Task.Delay(Timeout.Infinite, cancel);
            if (behaviour == SlowBehaviour.BlocksItsThread) Thread.Sleep(3_000);
            else await Task.Delay(3_000, CancellationToken.None);

            // It comes back when its command is long undone, and tries to write all the same.
            late.SetResult(await Record.ExceptionAsync(() => context.Tables.ExecuteAsync(AddNote, CancellationToken.None)));
        }));

        var start = Stopwatch.GetTimestamp();
        await AssertNothingIsSavedAsync(till, "module.too-slow");
        Assert.True(Stopwatch.GetElapsedTime(start).TotalSeconds is > 1.9 and < 2.9, $"{kind}, {behaviour}: took {Stopwatch.GetElapsedTime(start)}.");

        isSlow = false;
        Assert.Equal((kind, behaviour, "LHR-1-000001"), (kind, behaviour, (await SellAsync(till)).InvoiceNumber));
        if (behaviour != SlowBehaviour.Waits)
            Assert.IsType<ObjectDisposedException>(await late.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.Equal((kind, behaviour, 1), (kind, behaviour, await till.Site.Raw.ReadAsync<long>("SELECT COUNT(*) FROM fake_notes")));
    }

    private static FakeModule WithReport(Func<ReportRequest, IReportReader, CancellationToken, Task<int>> run) => new("fake", r =>
    {
        r.AddStructureStep("notes", FakeModule.Table("fake_notes"));
        r.AddReport(new FakeReport(run));
    });

    private static RunReport Report(Guid site) => new("fake.report", [site], Today, Today);

    private static async Task<string> ReportRefusalAsync(Till till, Guid site) =>
        (await Assert.ThrowsAsync<CommandRefusedException>(() => till.Site.AskAsync(Report(site)))).Code;

    private static Task<CompletedSale> SellAsync(Till till) => till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));

    private static async Task AssertNothingIsSavedAsync(Till till, string code)
    {
        var before = await CountAsync(till);
        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => SellAsync(till));
        Assert.Equal((code, before), (refusal.Code, await CountAsync(till)));
    }

    private static async Task<string> CountAsync(Till till)
    {
        var counts = new List<long>();
        foreach (var table in new[] { "documents", "events", "stock_entries", "cash_entries", "audit_entries", "commands", "fake_notes" })
            counts.Add(await till.Site.Raw.ReadAsync<long>($"SELECT COUNT(*) FROM {table}"));
        return string.Join(' ', counts);
    }

    private async Task<Till> OpenAsync(DatabaseKind kind, FakeModule module)
    {
        var site = await TestSite.CreateAsync(kind, server);
        await site.InstallAsync(module);
        return await Till.OpenAsync(site, module.Name);
    }

    private sealed class FakeReport(Func<ReportRequest, IReportReader, CancellationToken, Task<int>> run) : IReport
    {
        public string Name => "fake.report";

        public string RequiredPermission => EnginePermissions.ViewReports;

        public async Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel) =>
            new([new("Count", ColumnKind.Quantity)], [[(decimal)await run(request, reader, cancel)]]);
    }
}
