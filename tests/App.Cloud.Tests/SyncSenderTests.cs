using System.Net.Sockets;
using Engine.Contracts.Health;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Health;
using Engine.Runtime.Settings;
using Engine.Storage.Sync;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;
using Engine.Sync;

namespace App.Cloud.Tests;

public sealed class SyncSenderTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Records_arrive_compressed_and_both_sides_are_the_same()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await using var cloud = await CloudNode.StartAsync(Options(pair), Cancel);
        for (var i = 0; i < 50; i++) await SellAsync(pair);
        var wire = new Wire();
        using var connection = new CloudConnection(cloud.Address, pair.Sender, wire);
        Assert.NotNull(await Sender(pair, connection).SendAllAsync(sayHello: false, Cancel));
        await pair.CheckSameAsync();

        Assert.InRange(wire.Sent, 1, wire.Unpacked / 4);
        Assert.Null(await pair.Outbox.ReadNextAsync(Cancel));
    }

    [Fact]
    public async Task Each_failure_makes_it_wait_longer_and_one_success_is_enough_to_recover()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await using var cloud = await CloudNode.StartAsync(Options(pair), Cancel);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var waits = new List<TimeSpan>();
        var wire = new Wire { Failures = 9 };
        using var connection = new CloudConnection(cloud.Address, pair.Sender, wire);
        var problems = new List<string>();
        var sender = new SyncSender(
            pair.Outbox, connection, NoSettings, NoChange,
            async (time, _) =>
            {
                waits.Add(time);
                var problem = await pair.Till.Site.Raw.ReadAsync<string>("SELECT COALESCE(problem, 'none') FROM sync_state");
                Assert.Equal(waits.Count <= 9 ? SyncSender.NoConnection : "none", problem);
                if (waits.Count == 12) await stop.CancelAsync();
                stop.Token.ThrowIfCancellationRequested();
            },
            () => 50, (code, _) => problems.Add(code));
        await sender.RunAsync(stop.Token);

        Assert.Equal([2.5, 5, 10, 20, 40, 80, 150, 150, 150, 2, 2, 2], waits.Select(w => w.TotalSeconds));
        Assert.Equal(Enumerable.Repeat(SyncSender.NoConnection, 9), problems);
        await pair.CheckSameAsync();
    }

    [Fact]
    public async Task A_change_is_sent_soon_but_never_hurries_a_cloud_in_trouble()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.SendAllAsync();
        await using var cloud = await CloudNode.StartAsync(Options(pair), Cancel);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var waits = new List<TimeSpan>();
        var wire = new Wire { Failures = 2 };
        using var connection = new CloudConnection(cloud.Address, pair.Sender, wire);
        var change = new TaskCompletionSource();
        change.SetResult();
        var sender = new SyncSender(
            pair.Outbox, connection, NoSettings, () => waits.Count < 4 ? change.Task : NoChange(),
            async (time, cancel) =>
            {
                waits.Add(time);
                if (waits.Count == 5) await stop.CancelAsync();
                stop.Token.ThrowIfCancellationRequested();

                // As in real life, the pause only ends when somebody ends it.
                if (time == SyncSender.Pause) await Task.Delay(Timeout.Infinite, cancel);
            },
            () => 50, (_, _) => { });
        await sender.RunAsync(stop.Token);
        Assert.Equal([2.5, 5, 2, 0.3, 2], waits.Select(w => w.TotalSeconds));
    }

    [Theory]
    [InlineData(1, 100, 5)]
    [InlineData(6, 100, 160)]
    [InlineData(7, 100, 300)]
    [InlineData(7, 73, 219)]
    [InlineData(1_000_000, 100, 300)]
    public void It_never_waits_longer_than_five_minutes_and_not_exactly_as_long_as_others(int failures, int percent, int seconds) =>
        Assert.Equal(TimeSpan.FromSeconds(seconds), SyncSender.WaitAfter(failures, percent));

    [Fact]
    public async Task A_quiet_site_says_hello_once_a_minute_so_that_everyone_knows_the_connection_works()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await using var cloud = await CloudNode.StartAsync(Options(pair), Cancel);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var (wire, pauses) = (new Wire(), 0);
        using var connection = new CloudConnection(cloud.Address, pair.Sender, wire);
        await pair.SendAllAsync();
        var sender = new SyncSender(
            pair.Outbox, connection, NoSettings, NoChange,
            async (_, _) =>
            {
                pair.Till.Site.Time.Now += SyncSender.Pause;
                if (++pauses == 100) await stop.CancelAsync();
                stop.Token.ThrowIfCancellationRequested();
            },
            () => 50, (_, problem) => throw problem);
        await sender.RunAsync(stop.Token);

        Assert.InRange(wire.Requests, 3, 5);
        var now = pair.Till.Site.Time.Now;
        var last = DateTimeOffset.Parse(await pair.Till.Site.Raw.ReadAsync<string>("SELECT last_success_at FROM sync_state"), System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(now - last, TimeSpan.Zero, TimeSpan.FromSeconds(70));
        Assert.Equal(1, await pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM sync_sites WHERE received_at > '{now.AddSeconds(-70):yyyy-MM-ddTHH:mm:ss}'"));
    }

    [Fact]
    public async Task A_cloud_that_lost_records_gets_them_again_without_anyones_help()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await using var cloud = await CloudNode.StartAsync(Options(pair), Cancel);
        using var connection = new CloudConnection(cloud.Address, pair.Sender);
        var sender = Sender(pair, connection);
        await SellAsync(pair);
        await sender.SendAllAsync(sayHello: false, Cancel);

        // As if the cloud had to go back to a backup from before the first sale.
        await using (var raw = await pair.Cloud.OpenAsync(asOwner: true))
        await using (var command = raw.CreateCommand())
        {
            command.CommandText = "TRUNCATE documents, events, audit_entries, audit_ends, cash_entries CASCADE; UPDATE sync_sites SET last_number = 0, last_fingerprint = ''";
            await command.ExecuteNonQueryAsync(Cancel);
        }

        await sender.SendAllAsync(sayHello: true, Cancel);
        await pair.CheckSameAsync();
    }

    [Fact]
    public async Task A_site_that_is_older_than_the_cloud_stops_and_says_so()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await using var cloud = await CloudNode.StartAsync(Options(pair), Cancel);
        using var connection = new CloudConnection(cloud.Address, pair.Sender);
        await Sender(pair, connection).SendAllAsync(sayHello: false, Cancel);

        // As if someone put back a file from yesterday.
        await pair.Till.Site.Raw.ExecuteAsync("UPDATE outbox SET number = number - 5; UPDATE sync_state SET confirmed_number = confirmed_number - 5");
        var refusal = await Assert.ThrowsAsync<Engine.Core.Refusals.RefusedException>(() => Sender(pair, connection).SendAllAsync(sayHello: true, Cancel));
        Assert.Equal("sync.records-differ", refusal.Code);
    }

    [Fact]
    public async Task Staff_at_a_replaced_computer_are_told_not_to_sell_there_even_when_its_connection_is_gone_later()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.SendAllAsync();
        await using var cloud = await CloudNode.StartAsync(Options(pair), Cancel);
        await CloudNode.ReplaceAsync(Options(pair), pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
        await SellAsync(pair);

        var wire = new Wire();
        using var connection = new CloudConnection(cloud.Address, pair.Sender, wire);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var problems = new List<string>();
        var sender = new SyncSender(
            pair.Outbox, connection, NoSettings, NoChange,
            async (_, _) =>
            {
                Assert.Equal([SiteWarnings.Replaced], (await pair.Till.Site.AskAsync(new ReadHealth())).Warnings);
                wire.Failures = 1;
                if (problems.Count == 2) await stop.CancelAsync();
                stop.Token.ThrowIfCancellationRequested();
            },
            () => 50, (code, _) => problems.Add(code));
        await sender.RunAsync(stop.Token);
        Assert.Equal(["sync.replaced", SyncSender.NoConnection], problems);
    }

    [Theory]
    [InlineData("http://cloud.example", false)]
    [InlineData("ftp://cloud.example", false)]
    [InlineData("https://cloud.example", true)]
    [InlineData("http://127.0.0.1:5090", true)]
    [InlineData("http://localhost:5090", true)]
    [InlineData("http://192.168.1.5:5090", false)]
    public void Nothing_is_sent_where_others_could_read_it(string address, bool isSafe)
    {
        Assert.Equal(isSafe, CloudConnection.IsSafe(new Uri(address)));
        var identity = new SyncIdentity(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new SecretText("key"));
        if (isSafe) new CloudConnection(new Uri(address), identity).Dispose();
        else Assert.Throws<ArgumentException>(() => new CloudConnection(new Uri(address), identity));
    }

    internal static CloudNodeOptions Options(SyncPair pair) => new(pair.Cloud.AppConnection) { Address = "http://127.0.0.1:0", Time = pair.Till.Site.Time, SecretKey = new SecretText(new string('A', 64)), PasswordRounds = 10 };

    internal static Task SellAsync(SyncPair pair) => pair.Till.SendAsync(new CompleteSale(pair.Till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));

    internal static SyncSender Sender(SyncPair pair, CloudConnection connection) =>
        new(
        pair.Outbox, connection, (download, _) => pair.Till.SendAsync(new ReceiveSettings(download)), NoChange, Task.Delay, () => 50, (_, problem) => throw problem);

    /// <summary>For tests where only time makes it send.</summary>
    internal static Task NoChange() => new TaskCompletionSource().Task;

    /// <summary>For businesses that change their settings at the site.</summary>
    internal static Task NoSettings(SettingsDownload download, CancellationToken cancel) => throw new InvalidOperationException("The cloud must not send settings.");

    /// <summary>Sees what goes through the wire, and can cut it.</summary>
    private sealed class Wire() : DelegatingHandler(new SocketsHttpHandler())
    {
        public int Failures { get; set; }

        public int Requests { get; private set; }

        public long Sent { get; private set; }

        public long Unpacked { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath != SyncHeaders.BatchPath) return await base.SendAsync(request, cancellationToken);
            Requests++;

            // .NET has two ways to say it.
            if (Failures-- > 0) throw Failures % 2 == 0 ? new HttpRequestException("No internet") : new SocketException((int)SocketError.InvalidArgument);
            var body = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            Sent += body.Length;
            Unpacked += (await SyncMessage.UnpackAsync(new MemoryStream(body), cancellationToken)).Entries.Sum(e => (long)e.RowJson.Length);
            return await base.SendAsync(request, cancellationToken);
        }
    }
}
