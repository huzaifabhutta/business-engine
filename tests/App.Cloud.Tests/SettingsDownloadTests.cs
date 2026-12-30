using System.Net;
using App.Site;
using Engine.Contracts.Items;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Runtime.Items;
using Engine.Runtime.Settings;
using Engine.Storage.Sync;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sync;
using Engine.Sync;

namespace App.Cloud.Tests;

public sealed class SettingsDownloadTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_price_changed_in_the_cloud_is_used_at_the_site_about_a_minute_later()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), Cancel);
        using var connection = new CloudConnection(cloud.Address, pair.Sender);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var (time, start, waited) = (pair.Till.Site.Time, default(DateTimeOffset?), TimeSpan.MaxValue);
        var received = new List<bool>();
        var sender = new SyncSender(
            pair.Outbox, connection, (download, _) => { received.Add(download.IsComplete); return pair.Till.SendAsync(new ReceiveSettings(download)); }, SyncSenderTests.NoChange,
            async (_, _) =>
            {
                time.Now += SyncSender.Pause;
                if (start is null)
                {
                    Assert.True(await CloudNode.ManageAsync(SyncSenderTests.Options(pair), pair.Sender.BusinessId, Cancel));
                    await pair.SendToCloudAsync(new SaveItem(pair.Till.Large with { Price = new Money(1_900) }));
                    start = time.Now;
                }
                else if (waited == TimeSpan.MaxValue && await PriceAsync(pair) == 1_900)
                {
                    waited = time.Now - start.Value;
                }
                else if (time.Now - start > TimeSpan.FromMinutes(5))
                {
                    await stop.CancelAsync();
                }

                stop.Token.ThrowIfCancellationRequested();
            },
            () => 50, (_, problem) => throw problem);
        await sender.RunAsync(stop.Token);
        Assert.InRange(waited, TimeSpan.Zero, TimeSpan.FromSeconds(75));
        Assert.Equal([true], received);

        // A day later it gets all of them once more, even if nothing is new.
        time.Now += TimeSpan.FromDays(1);
        var newest = (await sender.SendAllAsync(sayHello: true, Cancel))!.SettingsVersion;
        Assert.True(await sender.ReceiveSettingsAsync(newest, Cancel));
        Assert.False(await sender.ReceiveSettingsAsync(newest, Cancel));
        Assert.Equal([true, true], received);
    }

    [Fact]
    public async Task A_download_that_is_cut_after_any_byte_leaves_the_old_settings_working()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), Cancel);
        var wire = new CutWire();
        using var connection = new CloudConnection(cloud.Address, pair.Sender, wire);
        var sender = SyncSenderTests.Sender(pair, connection);
        await sender.SendAllAsync(sayHello: true, Cancel);
        await CloudNode.ManageAsync(SyncSenderTests.Options(pair), pair.Sender.BusinessId, Cancel);
        await pair.SendToCloudAsync(new SaveItem(pair.Till.Large with { Price = new Money(1_900) }));
        await pair.SendToCloudAsync(new SaveItem(pair.Till.Small with { Name = "Tiny" }));
        var newest = (await sender.SendAllAsync(sayHello: true, Cancel))!.SettingsVersion;
        var length = (await connection.ReadSettingsAsync(0, Cancel), wire.Last).Last;
        Assert.InRange(length, 200, 20_000);

        var cut = 0;
        for (; cut < length; cut++)
        {
            wire.Cut = cut;
            if (await Record.ExceptionAsync(() => sender.ReceiveSettingsAsync(newest, Cancel)) is null) break;
            if (cut % 100 != 0) continue;
            await CheckOldAsync();
            await SyncSenderTests.SellAsync(pair);
        }

        // Only the end of the compression was missing by then, so all settings were there.
        Assert.InRange(length - cut, 1, 20);
        foreach (var table in SettingsTables.All(pair.Till.Site.Modules.Structures)) await pair.CheckSameAsync(table);
        Assert.Equal(1_900, await PriceAsync(pair));
        Assert.Single(await pair.Till.Site.AskAsync(new FindItems("Tiny")));
        Assert.Equal(newest, (await pair.Outbox.ReadSettingsVersionAsync(Cancel)).Version);

        async Task CheckOldAsync()
        {
            Assert.Equal((0, null), await pair.Outbox.ReadSettingsVersionAsync(Cancel));
            Assert.Equal(pair.Till.Large.Price, new Money(await PriceAsync(pair)));
        }
    }

    [Fact]
    public async Task The_site_program_applies_new_settings_and_tells_its_screens()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var options = SyncSenderTests.Options(pair) with { Time = TimeProvider.System };
        await using var cloud = await CloudNode.StartAsync(options, Cancel);
        await pair.Till.Site.BecomeLiveAsync(Sample.Submission with { Mode = Engine.Core.Taxes.OperatingMode.Live, Registrations = new Dictionary<string, string> { ["1"] = "700001" } });
        await pair.SendAllAsync();
        await CloudNode.ManageAsync(options, pair.Sender.BusinessId, Cancel);
        await pair.SendToCloudAsync(new SaveItem(pair.Till.Large with { Price = new Money(1_900) }));

        // The key of before stops, and the program uses its own.
        var key = await CloudNode.AllowAsync(options, pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
        var folder = pair.Till.Site.Raw.Folder;
        await File.WriteAllTextAsync(Path.Combine(folder, "node-id"), $"{pair.Sender.NodeId}", Cancel);
        await File.WriteAllTextAsync(Path.Combine(folder, "cloud-key"), key.Reveal(), Cancel);
        await using var node = await SiteNode.StartAsync(new SiteNodeOptions(folder) { Address = "http://127.0.0.1:0", Cloud = cloud.Address }, Cancel);
        for (var i = 0; i < 100 && await PriceAsync(pair) != 1_900; i++) await Task.Delay(100, Cancel);
        Assert.Equal(1_900, await PriceAsync(pair));
        Assert.Equal(1, await pair.Till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM events WHERE type = 'settings.received'"));
        Assert.Equal($"{Guid.Empty}", await pair.Till.Site.Raw.ReadAsync<string>("SELECT user_id FROM audit_entries WHERE action = 'settings.received'"));
    }

    [Fact]
    public async Task Only_a_known_site_of_a_business_in_the_cloud_gets_settings()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), Cancel);
        await pair.SendAllAsync();
        using var known = new CloudConnection(cloud.Address, pair.Sender);
        Assert.Equal("settings.managed-at-site", (await Assert.ThrowsAsync<CloudRefusedException>(() => known.ReadSettingsAsync(0, Cancel))).Code);

        await CloudNode.ManageAsync(SyncSenderTests.Options(pair), pair.Sender.BusinessId, Cancel);
        Assert.NotEmpty((await known.ReadSettingsAsync(0, Cancel)).Rows);
        using var stranger = new CloudConnection(cloud.Address, pair.Sender with { Key = new SecretText(new string('x', 64)) });
        Assert.Equal("sync.unknown-site", (await Assert.ThrowsAsync<CloudRefusedException>(() => stranger.ReadSettingsAsync(0, Cancel))).Code);
        Assert.Equal("request.invalid", (await Assert.ThrowsAsync<CloudRefusedException>(() => known.ReadSettingsAsync(-1, Cancel))).Code);
    }

    private static async Task<decimal> PriceAsync(SyncPair pair) =>
        await pair.Till.Site.Raw.ReadAsync<long>("SELECT price_paisa FROM items WHERE code = 'L'") / 100m;

    /// <summary>Cuts settings on their way, as if that was all. A connection that ends with a fault is easier to notice.</summary>
    private sealed class CutWire() : DelegatingHandler(new SocketsHttpHandler())
    {
        // Asking the cloud thousands of times for the same settings would only test how patient it is.
        private byte[] _settings = [];

        public int? Cut { get; set; }

        public int Last => _settings.Length;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath != SyncHeaders.SettingsPath) return await base.SendAsync(request, cancellationToken);
            if (Cut is { } cut) return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_settings, 0, cut) };
            var answer = await base.SendAsync(request, cancellationToken);
            if (answer.IsSuccessStatusCode) _settings = await answer.Content.ReadAsByteArrayAsync(cancellationToken);
            return answer;
        }
    }
}
