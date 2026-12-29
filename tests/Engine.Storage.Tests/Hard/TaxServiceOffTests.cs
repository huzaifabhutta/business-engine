using System.Diagnostics;
using Engine.Contracts.Tax;
using Engine.Storage.Tests.Taxes;

namespace Engine.Storage.Tests.Hard;

/// <summary>What happens at the counter when the program of the tax authority stays away for days.</summary>
[Collection(nameof(SaleSpeedTests))]
public sealed class TaxServiceOffTests(PostgresServer server)
{
    private const int Days = 7;
    private const int SalesPerDay = 2_000;

    [Fact]
    [Trait("Speed", "Slow")]
    public async Task A_week_without_the_tax_service_slows_neither_selling_nor_the_sending_afterwards()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var site = till.Site;
        var before = await MeasureAsync(() => TaxedTill.SellAsync(till));
        await new History(DateOnly.FromDateTime(site.Time.Now.UtcDateTime).AddDays(-Days), Days, SalesPerDay).FillAsync(site.Raw, site.Business, site.Site);
        await site.Raw.ExecuteAsOwnerAsync(
            """
            INSERT INTO tax_submissions (document_id, business_id, site_id, number, station_code)
            SELECT document_id, business_id, site_id, 1000 + ROW_NUMBER() OVER (ORDER BY completed_at, document_id), '1' FROM documents d
            WHERE NOT EXISTS (SELECT 1 FROM tax_submissions s WHERE s.document_id = d.document_id);
            INSERT INTO document_tax (document_id, business_id, status, message, updated_at, station_code, queue_number)
            SELECT document_id, business_id, 'Pending', 'tax.service-off', '2026-12-28T10:00:00.000Z', station_code, number FROM tax_submissions WHERE number > 1000
            ON CONFLICT (document_id) DO UPDATE SET status = excluded.status, message = excluded.message,
              station_code = excluded.station_code, queue_number = excluded.queue_number;
            """);
        Assert.InRange((await site.AskAsync(new ReadTaxBacklog())).WaitingCount, Days * SalesPerDay, int.MaxValue);

        var after = await MeasureAsync(() => TaxedTill.SellAsync(till));
        var next = await MeasureAsync(() => till.ReadAsync(t => t.Tax.ReadNextAsync(true, CancellationToken.None)));
        var list = await MeasureAsync(() => site.AskAsync(new ReadTaxBacklog()));
        TestContext.Current.SendDiagnosticMessage($"95% of sales within {before:0.0} ms before and {after:0.0} ms after. The next one is found in {next:0.0} ms, and the list in {list:0.0} ms.");
        Assert.True(after < (before * 2) + 5, $"95% of sales took {before:0.0} ms before and {after:0.0} ms after.");
        Assert.True(next < 5, $"95% of the time, finding the next one took {next:0.0} ms or less.");
        Assert.True(list < 50, $"95% of the time, the list took {list:0.0} ms or less.");
    }

    private static async Task<double> MeasureAsync(Func<Task> work)
    {
        var times = new List<double>();
        for (var i = 0; i < 200; i++)
        {
            var start = Stopwatch.GetTimestamp();
            await work();
            times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }

        return times.Order().ElementAt((int)(times.Count * 0.95));
    }
}
