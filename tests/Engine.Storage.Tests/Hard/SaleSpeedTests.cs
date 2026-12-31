using System.Diagnostics;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Storage.Tests.Backups;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Hard;

/// <summary>Runs alone, because other tests would take the computer's time.</summary>
[CollectionDefinition(nameof(SaleSpeedTests), DisableParallelization = true)]
[Collection(nameof(SaleSpeedTests))]
public sealed class SaleSpeedTests(PostgresServer server)
{
    private const int Sales = 300;

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Speed", "Measured")]
    public async Task Sales_stay_fast_with_two_years_of_data()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        await History.TwoYears.FillAsync(till.Site.Raw, till.Site.Business, till.Site.Site);
        await History.TwoYears.FillEntriesAsync(till.Site.Raw, till.Site.Business, till.Site.Site, till.Small.ItemId);

        var (sales, receipts) = (new List<double>(), new List<double>());
        for (var i = 0; i < Sales; i++)
        {
            var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
            sales.Add(await MeasureAsync(() => till.SendAsync(new CompleteSale(sale))));
            receipts.Add(await MeasureAsync(() => till.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper))));
        }

        TestContext.Current.SendDiagnosticMessage(
            $"95% of sales within {Percentile95(sales):0.0} ms, slowest {sales.Max():0.0} ms. 95% of receipts within {Percentile95(receipts):0.0} ms");
        Assert.True(Percentile95(sales) < 200, $"95% of sales took {Percentile95(sales):0.0} ms or less.");
        Assert.True(Percentile95(receipts) < 50, $"95% of receipts took {Percentile95(receipts):0.0} ms or less.");
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Speed", "Measured")]
    public async Task Sales_stay_fast_while_two_years_of_data_are_backed_up()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        await History.TwoYears.FillAsync(till.Site.Raw, till.Site.Business, till.Site.Site);
        await History.TwoYears.FillEntriesAsync(till.Site.Raw, till.Site.Business, till.Site.Site, till.Small.ItemId);

        var start = Stopwatch.GetTimestamp();
        var backup = Task.Run(() => BackupMakerTests.Maker(till.Site).MakeAsync(till.Site.Time.Now, TestContext.Current.CancellationToken), TestContext.Current.CancellationToken);
        var sales = new List<double>();
        while (!backup.IsCompleted) sales.Add(await MeasureAsync(() => till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))))));
        var made = await backup;

        TestContext.Current.SendDiagnosticMessage(
            $"Database {new FileInfo(Path.Combine(till.Site.Raw.Folder, "site.db")).Length / 1e6:0} MB, backup {new FileInfo(made.File).Length / 1e6:0} MB in "
            + $"{Stopwatch.GetElapsedTime(start).TotalSeconds:0.0} s. {sales.Count} sales, 95% within {Percentile95(sales):0.0} ms, slowest {sales.Max():0.0} ms");
        Assert.True(sales.Count > 50, $"Only {sales.Count} sales were possible.");
        Assert.True(Percentile95(sales) < 200, $"95% of sales took {Percentile95(sales):0.0} ms or less.");
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Speed", "Measured")]
    public async Task Two_years_of_data_are_checked_for_damage_before_anyone_gets_impatient()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        await History.TwoYears.FillAsync(till.Site.Raw, till.Site.Business, till.Site.Site);
        await History.TwoYears.FillEntriesAsync(till.Site.Raw, till.Site.Business, till.Site.Site, till.Small.ItemId);
        var file = Path.Combine(till.Site.Raw.Folder, "site.db");
        var time = await MeasureAsync(async () => Assert.Null(await SqliteDatabase.FindDamageAsync($"Data Source={file}", TestContext.Current.CancellationToken)));
        TestContext.Current.SendDiagnosticMessage($"{new FileInfo(file).Length / 1e6:0} MB checked in {time:0} ms");
        Assert.True(time < 5_000, $"The check took {time:0} ms.");
    }

    private static async Task<double> MeasureAsync(Func<Task> work)
    {
        var start = Stopwatch.GetTimestamp();
        await work();
        return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private static double Percentile95(List<double> times) => times.Order().ElementAt((int)(times.Count * 0.95));
}
