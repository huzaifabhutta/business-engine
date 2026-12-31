using App.Cloud.Tests.Online;
using Engine.Storage.Tests;

namespace App.Cloud.Tests.Hard;

[Collection(nameof(LoadTests))]
public sealed class NightSpeedTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Speed", "Measured")]
    public async Task The_night_of_ten_busy_sites_opens_within_two_seconds()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        await SyncSenderTests.SellAsync(cloud.Pair);
        await cloud.Pair.SendAllAsync();
        var sites = new List<Guid> { owner.Site };
        for (var i = 2; i <= 10; i++)
        {
            sites.Add(await cloud.AddSiteAsync(owner.Business, $"Site {i}"));
            await CloudNode.AllowAsync(SyncSenderTests.Options(cloud.Pair), owner.Business, sites[^1], Cancel);
        }

        // 500 bills a day at each site, for 20 days.
        await cloud.Pair.Cloud.ExecuteAsOwnerAsync(
            $$"""
            SET row_security = off;
            SET session_replication_role = replica;
            CREATE TEMP TABLE copies AS
              SELECT gen_random_uuid() AS id, s.site, n, to_char(date '2026-12-29' - (1 + n / 500), 'YYYY-MM-DD') AS day
              FROM unnest(ARRAY['{{string.Join("','", sites)}}']::uuid[]) AS s(site), generate_series(0, 9999) AS n;
            INSERT INTO documents SELECT c.id, d.business_id, c.site, d.kind, NULL, NULL, d.operator_id, 'X-' || c.n, d.completed_at, c.day, d.header_json, d.is_test_mode,
                d.discount_basis, d.language, d.labels_json, d.discount_paisa, d.net_paisa, d.tax_paisa
              FROM copies c, (SELECT * FROM documents LIMIT 1) d;
            INSERT INTO document_lines SELECT c.id, l.position, l.business_id, gen_random_uuid(), NULL, l.item_id, l.variant_id, l.stock_tag, l.name, l.quantity_thousandths,
                l.unit_price_paisa, l.price_basis, l.discount_paisa, l.net_paisa, l.tax_paisa, l.tax_category, l.tax_rate_hundredths
              FROM copies c, (SELECT * FROM document_lines) l;
            INSERT INTO document_payments SELECT c.id, p.position, p.business_id, p.method, p.amount_paisa, p.reference FROM copies c, (SELECT * FROM document_payments) p;
            ANALYZE;
            """);

        _ = await owner.AskAsync("ReadNight", new { date = "2026-12-27" });
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var night = await owner.AskAsync("ReadNight", new { date = "2026-12-28" });
        watch.Stop();

        Assert.Equal(5_001, night.GetProperty("sites").EnumerateArray().Sum(s => s.GetProperty("bills").GetInt32()));
        TestContext.Current.SendDiagnosticMessage($"The night of 10 sites took {watch.ElapsedMilliseconds} ms.");
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"It took {watch.ElapsedMilliseconds} ms.");
    }
}
