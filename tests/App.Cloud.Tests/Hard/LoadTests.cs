using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Engine.Contracts.Security;
using Engine.Storage.Sync;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sync;
using Engine.Sync;

namespace App.Cloud.Tests.Hard;

/// <summary>Whatever measures time runs alone, so that other tests cannot make it slower, nor it them.</summary>
[CollectionDefinition(nameof(LoadTests), DisableParallelization = true)]
[Collection(nameof(LoadTests))]
public sealed partial class LoadTests(PostgresServer server)
{
    private const int Sites = 100;
    private const int EventsPerSecond = 500;

    // As long as a site waits between two messages.
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(2);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>
    /// In the suite it takes 10 seconds. LOAD_SECONDS=300 is the real measurement, for which PostgreSQL also writes as
    /// carefully as in real life.
    /// </summary>
    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Speed", "Measured")]
    public async Task A_hundred_sites_send_five_hundred_events_a_second_and_nothing_piles_up()
    {
        var seconds = int.TryParse(Environment.GetEnvironmentVariable("LOAD_SECONDS"), CultureInfo.InvariantCulture, out var asked) ? asked : 10;
        await using var pair = await SyncPair.OpenAsync(server);
        var setUp = (await pair.SendAllAsync()).SelectMany(b => b.Entries).ToArray();
        await SyncSenderTests.SellAsync(pair);
        var sale = (await pair.SendAllAsync()).SelectMany(b => b.Entries).ToArray();
        var eventsPerSale = sale.Count(e => e.Table == "events");
        Assert.True(eventsPerSale > 0);

        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), Cancel);
        var sites = await Task.WhenAll(Enumerable.Range(0, Sites).Select(_ => BusySite.OpenAsync(cloud, pair, setUp, sale)));
        if (asked > 0)
        {
            foreach (var setting in new[] { "fsync", "full_page_writes", "synchronous_commit", "autovacuum" }) await pair.Cloud.ExecuteAsOwnerAsync($"ALTER SYSTEM SET {setting} = on");
            await pair.Cloud.ExecuteAsOwnerAsync("SELECT pg_reload_conf()");
        }

        var before = await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM events");
        var salesPerMessage = (int)Math.Ceiling(EventsPerSecond * Pause.TotalSeconds / Sites / eventsPerSale);
        var messages = (int)(seconds / Pause.TotalSeconds);
        var delays = new ConcurrentQueue<(int Message, double Milliseconds)>();
        var clock = Stopwatch.StartNew();
        await Task.WhenAll(sites.Select((site, i) => Task.Run(
            async () =>
            {
                for (var message = 0; message < messages; message++)
                {
                    // Each message has its time. If the cloud is too slow, they all become later and later.
                    var due = (Pause * message) + (Pause * i / Sites);
                    if (due > clock.Elapsed) await Task.Delay(due - clock.Elapsed, Cancel);
                    await site.SellAsync(salesPerMessage);
                    delays.Enqueue((message, (clock.Elapsed - due).TotalMilliseconds));
                }
            },
            Cancel)));
        var time = clock.Elapsed;

        var received = await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM events") - before;
        var perSecond = received / time.TotalSeconds;
        var (all, last) = (delays.Select(d => d.Milliseconds).Order().ToArray(), delays.Where(d => d.Message == messages - 1).Max(d => d.Milliseconds));
        TestContext.Current.SendDiagnosticMessage(string.Create(
            CultureInfo.InvariantCulture,
            $"{time.TotalSeconds:0} s: {perSecond:0} events a second in {perSecond / eventsPerSale * sale.Length:0} rows. Saved after {all[all.Length / 2]:0} ms (half), {all[(int)(all.Length * 0.95)]:0} ms (95%), {all[^1]:0} ms (slowest)."));

        Assert.Equal(Sites * messages * salesPerMessage * eventsPerSale, received);
        Assert.Equal((Sites * messages * salesPerMessage) + 1, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM documents"));
        Assert.True(received >= EventsPerSecond * Pause.TotalSeconds * messages, $"Only {received} events were sent.");

        // Every message of the last round was saved before the next one would have come.
        Assert.True(last < Pause.TotalMilliseconds, $"The last messages were saved after {last:0} ms.");
        foreach (var site in sites) site.Dispose();
    }

    /// <summary>A site of a business of its own, which repeats the records of a real sale with new IDs and numbers.</summary>
    private sealed partial class BusySite : IDisposable
    {
        private readonly Dictionary<Guid, Guid> _lasting = [];
        private readonly IReadOnlyList<SyncEntry> _sale;
        private readonly CloudConnection _connection;
        private long _last;
        private string _fingerprint = string.Empty;
        private int _sales;

        private BusySite(CloudNode cloud, SyncIdentity identity, IReadOnlyList<SyncEntry> sale) => (_connection, _sale) = (new CloudConnection(cloud.Address, identity), sale);

        public static async Task<BusySite> OpenAsync(CloudNode cloud, SyncPair pair, SyncEntry[] setUp, IReadOnlyList<SyncEntry> sale)
        {
            var identity = new SyncIdentity(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new SecretText(new string('s', 64)));
            await pair.Inbox.AllowAsync(identity.BusinessId, identity.SiteId, identity.Key, Cancel);
            var site = new BusySite(cloud, identity, sale);
            site._lasting[pair.Sender.BusinessId] = identity.BusinessId;
            site._lasting[pair.Sender.SiteId] = identity.SiteId;

            // People, items and the like stay the same for all sales of this site.
            foreach (var id in setUp.SelectMany(e => Id().Matches(e.RowJson)).Select(m => Guid.Parse(m.Value))) site._lasting.TryAdd(id, Guid.NewGuid());
            await site.SendAsync([.. setUp.Select(e => e with { RowJson = Replace(e.RowJson, site._lasting) })]);
            return site;
        }

        public Task SellAsync(int count)
        {
            var entries = new List<SyncEntry>();
            for (var i = 0; i < count; i++)
            {
                var number = ++_sales;
                var ids = new Dictionary<Guid, Guid>(_lasting);
                foreach (var entry in _sale)
                {
                    foreach (Match id in Id().Matches(entry.RowJson)) ids.TryAdd(Guid.Parse(id.Value), Guid.CreateVersion7());
                    var row = Replace(entry.RowJson, ids).Replace("LHR-1-000001", $"LHR-1-{number:000000}", StringComparison.Ordinal);
                    entries.Add(entry with { RowJson = Sequence().Replace(row, m => $"\"sequence\":{long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) + (number * 10)}") });
                }
            }

            return SendAsync(entries);
        }

        public void Dispose() => _connection.Dispose();

        private async Task SendAsync(IReadOnlyList<SyncEntry> entries)
        {
            var batch = new SyncBatch(_last + 1, _fingerprint, _last == 0, true, entries);
            var answer = await _connection.SendAsync(batch, Cancel);
            Assert.Equal(batch.Last, answer.LastNumber);
            (_last, _fingerprint) = (batch.Last, answer.LastFingerprint);
        }

        private static string Replace(string row, Dictionary<Guid, Guid> ids) => Id().Replace(row, m =>
        {
            var id = $"{ids[Guid.Parse(m.Value)]}";
            return m.Value.Any(char.IsAsciiLetterUpper) ? id.ToUpperInvariant() : id;
        });

        [GeneratedRegex("[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}")]
        private static partial Regex Id();

        [GeneratedRegex("\"sequence\":(\\d+)")]
        private static partial Regex Sequence();
    }
}
