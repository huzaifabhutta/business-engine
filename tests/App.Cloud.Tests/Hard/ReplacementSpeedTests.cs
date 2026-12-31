using System.Diagnostics;
using App.Site;
using App.Site.Recovery;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Hard;
using Engine.Storage.Tests.Sync;
using Modules.SelfOrdering;

namespace App.Cloud.Tests.Hard;

public sealed class ReplacementSpeedTests(PostgresServer server)
{
    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Speed", "Measured")]
    public async Task Two_years_of_sales_are_at_the_new_computer_long_before_an_hour_has_passed()
    {
        await using var pair = await SyncPair.OpenAsync(server, new SelfOrderingModule());
        await pair.SendAllAsync();
        await History.TwoYears.FillAsync(pair.Cloud, pair.Sender.BusinessId, pair.Sender.SiteId);
        await History.TwoYears.FillEntriesAsync(pair.Cloud, pair.Sender.BusinessId, pair.Sender.SiteId, pair.Till.Small.ItemId);
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), TestContext.Current.CancellationToken);
        var code = await CloudNode.ReplaceAsync(SyncSenderTests.Options(pair), pair.Sender.BusinessId, pair.Sender.SiteId, TestContext.Current.CancellationToken);
        var folder = Directory.CreateTempSubdirectory("engine-replacement");
        var line = new Counter();
        var start = Stopwatch.GetTimestamp();
        await new SiteReplacement(new SiteNodeOptions(folder.FullName) { Cloud = cloud.Address, Time = pair.Till.Site.Time }, () => code.Text.Reveal(), _ => { }) { Handler = line }
            .RunAsync(TestContext.Current.CancellationToken);
        var work = Stopwatch.GetElapsedTime(start);
        var size = new FileInfo(Path.Combine(folder.FullName, "site.db")).Length;
        folder.Delete(recursive: true);

        // As with a common connection of 4 Mbps, and 150 ms for each question.
        var total = work + TimeSpan.FromSeconds(line.Bytes * 8 / 4_000_000.0) + (TimeSpan.FromMilliseconds(150) * line.Requests);
        TestContext.Current.SendDiagnosticMessage(
            $"{size / 1e6:0} MB of records, {line.Bytes / 1e6:0} MB in {line.Requests} messages: {work.TotalSeconds:0} s of work, {total.TotalMinutes:0.0} minutes in all. " + string.Join(", ", line.Times.OrderByDescending(t => t.Value).Take(8).Select(t => $"{t.Key} {t.Value.TotalSeconds:0.0} s")));
        Assert.True(size > 50_000_000, $"Only {size} bytes arrived.");
        Assert.True(total < TimeSpan.FromMinutes(20), $"It would take {total}.");
    }

    private sealed class Counter() : DelegatingHandler(new SocketsHttpHandler())
    {
        public long Bytes { get; private set; }

        public Dictionary<string, TimeSpan> Times { get; } = [];

        public int Requests { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var start = Stopwatch.GetTimestamp();
            var response = await base.SendAsync(request, cancellationToken);
            await response.Content.LoadIntoBufferAsync(cancellationToken);
            Bytes += response.Content.Headers.ContentLength!.Value + (request.Content?.Headers.ContentLength ?? 0);
            Requests++;
            var name = request.RequestUri!.Query.Split('&')[0];
            Times[name] = Times.GetValueOrDefault(name) + Stopwatch.GetElapsedTime(start);
            return response;
        }
    }
}
