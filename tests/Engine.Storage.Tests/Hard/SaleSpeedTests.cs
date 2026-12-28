using System.Diagnostics;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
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

    private static async Task<double> MeasureAsync(Func<Task> work)
    {
        var start = Stopwatch.GetTimestamp();
        await work();
        return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private static double Percentile95(List<double> times) => times.Order().ElementAt((int)(times.Count * 0.95));
}
