using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Hard;

/// <summary>The site node as a program of its own, on a database with 50,000 items and two years of sales.</summary>
[Collection(nameof(SaleSpeedTests))]
public sealed class SiteNodeSpeedTests(PostgresServer server)
{
    private const int Items = 50_000;
    private const string EmptyJson = "'{}'";

    private static string Program => Path.Combine(AppContext.BaseDirectory, "..", "..", "App.Site", "debug", "App.Site.dll");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Speed", "Measured")]
    public async Task A_node_with_a_large_database_starts_finds_items_and_uses_memory_within_its_limits()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var site = till.Site;
        await History.TwoYears.FillAsync(site.Raw, site.Business, site.Site);
        await History.TwoYears.FillEntriesAsync(site.Raw, site.Business, site.Site, till.Small.ItemId);
        await FillItemsAsync(site);
        await File.WriteAllTextAsync(Path.Combine(site.Raw.Folder, "node-id"), $"{Guid.NewGuid()}", Cancel);

        var started = Stopwatch.GetTimestamp();
        using var program = Process.Start(new ProcessStartInfo(
            DotnetProgram.Path, [Program, "--data", site.Raw.Folder, "--address", "http://127.0.0.1:0"])
        { RedirectStandardOutput = true })!;
        try
        {
            var ready = await program.StandardOutput.ReadLineAsync(Cancel);
            using var http = new HttpClient { BaseAddress = new Uri(ready!["Ready at ".Length..]) };
            using (await http.GetAsync("/v1/health", Cancel)) { }
            var start = Stopwatch.GetElapsedTime(started).TotalSeconds;
            await SignInAsync(http, site);

            string[] texts = ["ITEM-25000", "chai 7", "size 49 name", "4999", "nothing like this", "name"];
            var times = new List<double>();
            for (var i = 0; i < 120; i++)
            {
                var asked = Stopwatch.GetTimestamp();
                using var found = await http.PostAsJsonAsync("/v1/queries/FindItems", new { text = texts[i % texts.Length] }, Cancel);
                var answer = await found.Content.ReadFromJsonAsync<JsonElement>(Cancel);
                times.Add(Stopwatch.GetElapsedTime(asked).TotalMilliseconds);
                Assert.Equal(i % texts.Length == 4 ? 0 : 1, Math.Min(1, answer.GetProperty("result").GetArrayLength()));
            }

            foreach (var name in new[] { "SalesByItem", "SalesSummary", "Stock" })
            {
                using var report = await http.PostAsJsonAsync(
                    "/v1/queries/RunReport", new { name, siteIds = new[] { site.Site }, from = "2024-12-28", to = "2026-12-28" }, Cancel);
                report.EnsureSuccessStatusCode();
            }

            program.Refresh();
            var (p95, memory) = (times.Order().ElementAt((int)(times.Count * 0.95)), program.WorkingSet64 / 1_000_000);
            TestContext.Current.SendDiagnosticMessage(
                $"Node ready after {start:0.0} s, 95% of item searches within {p95:0} ms, slowest {times.Max():0} ms, memory {memory} MB");
            Assert.True(start < 10, $"The start took {start} s.");
            Assert.True(p95 < 100, $"95% of the searches took {p95} ms or less.");
            Assert.True(memory < 500, $"The node uses {memory} MB.");
        }
        finally
        {
            program.Kill();
            await program.WaitForExitAsync(CancellationToken.None);
        }
    }

    private static async Task SignInAsync(HttpClient http, TestSite site)
    {
        (string, object)[] headers =
        [
            ("X-Business-Id", site.Business), ("X-Site-Id", site.Site), ("X-Device-Id", site.Device), ("X-Device-Key", site.DeviceKey.Reveal()),
            ("X-User-Id", site.User), ("X-Command-Id", Guid.NewGuid()),
        ];
        foreach (var (name, value) in headers) http.DefaultRequestHeaders.Add(name, $"{value}");
        using var signedIn = await http.PostAsJsonAsync("/v1/commands/SignIn", new { pin = TestSite.OwnerPin.Reveal() }, Cancel);
        var result = (await signedIn.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("result");
        http.DefaultRequestHeaders.Add("X-Sign-In-Code", result.GetProperty("code").GetString());
    }

    private static async Task FillItemsAsync(TestSite site)
    {
        await using var connection = await site.Raw.OpenAsync(asOwner: true);
        await using var command = connection.CreateCommand();
        command.CommandText =
            $"""
            WITH RECURSIVE s(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM s WHERE i < {Items})
            INSERT INTO items (item_id, business_id, code, name, search_text, unit, tax_category, price_paisa, price_basis, is_stock_tracked, is_active, attributes_json)
            SELECT '00000009-0000-7000-8000-' || printf('%012X', i), '{site.Raw.Id(site.Business)}', 'ITEM-' || i, 'Chai size ' || (i % 50) || ' name ' || i,
              'item-' || i || ' chai size ' || (i % 50) || ' name ' || i, 'piece', 'standard', 10000, 'ExcludesTax', 1, 1, {EmptyJson} FROM s;
            """;
        await command.ExecuteNonQueryAsync(Cancel);
    }
}
