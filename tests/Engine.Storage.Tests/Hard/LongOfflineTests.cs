using System.Diagnostics;
using Engine.Contracts.Sales;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;

namespace Engine.Storage.Tests.Hard;

/// <summary>What happens to a site when the internet stays away.</summary>
[Collection(nameof(SaleSpeedTests))]
public sealed class LongOfflineTests(PostgresServer server)
{
    private const int Days = 30;
    private const int SalesPerDay = 2_000;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Speed", "Measured")]
    public async Task Thirty_days_without_internet_neither_stop_nor_slow_selling()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.SendAllAsync();
        var site = pair.Till.Site;
        var before = await MeasureAsync(pair.Till);

        // The records of 30 full days, which all wait to be sent. Then the engine works through 30 days itself.
        var today = DateOnly.FromDateTime(site.Time.Now.UtcDateTime);
        await new History(today.AddDays(-Days), Days, SalesPerDay).FillAsync(site.Raw, site.Business, site.Site);
        for (var day = 0; day < Days; day++)
        {
            await MixedWork.DoAsync(pair.Till);
            site.Time.Now += TimeSpan.FromDays(1);
        }

        var waiting = await site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM outbox");
        Assert.True(waiting > Days * SalesPerDay * 6, $"Only {waiting} records wait.");
        var after = await MeasureAsync(pair.Till);
        var size = new DirectoryInfo(site.Raw.Folder).EnumerateFiles().Sum(f => f.Length) / 1_000_000;
        TestContext.Current.SendDiagnosticMessage(
            $"95% of sales within {before:0.0} ms before, {after:0.0} ms after {Days} days offline. {waiting} records wait. All files have {size} MB.");
        Assert.True(after < 200, $"95% of sales took {after:0.0} ms or less.");
        Assert.True(after < (before * 2) + 5, $"95% of sales took {before:0.0} ms before and {after:0.0} ms after.");

        // Reading what comes next stays quick as well.
        var start = Stopwatch.GetTimestamp();
        Assert.NotEmpty((await pair.Outbox.ReadNextAsync(Cancel))!.Entries);
        Assert.True(Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(1));
    }

    private static async Task<double> MeasureAsync(Till till)
    {
        var times = new List<double>();
        for (var i = 0; i < 300; i++)
        {
            var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
            var start = Stopwatch.GetTimestamp();
            await till.SendAsync(new CompleteSale(sale));
            times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }

        return times.Order().ElementAt((int)(times.Count * 0.95));
    }
}
