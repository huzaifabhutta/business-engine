using App.Cloud.Recovery.Tests.Recovery;
using App.Cloud.Tests;
using App.Cloud.Tests.Requests;
using App.Site;
using App.Site.Licences;
using Engine.Contracts.Cash;
using Engine.Contracts.Commands;
using Engine.Contracts.Queries;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Licences;
using Engine.Runtime.Licences;
using Engine.Runtime.Online;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;
using Engine.Sync;
using Modules.Restaurant;

namespace App.Cloud.Recovery.Tests.Licences;

/// <summary>A real site and a real online service. Only the clock is moved.</summary>
public sealed class RenewedLicenceTests(PostgresServer server) : ReplacementWork(server), IDisposable
{
    private readonly LicenceKey _service = LicenceKey.Create();

    void IDisposable.Dispose()
    {
        _service.Dispose();
        Dispose();
    }

    [Fact]
    public async Task The_licence_is_renewed_every_day_and_nobody_does_anything()
    {
        await using var pair = await OpenAsync();
        await using var cloud = await CloudNode.StartAsync(Cloud(pair), Cancel);
        await using var site = await SiteNode.StartAsync(await PrepareAsync(pair, cloud.Address), Cancel);
        for (var day = 1; day <= 5; day++)
        {
            var number = day;
            await HandoverSite.UntilAsync(() => HasNumberAsync(pair, number), 10, $"Not renewed on day {day}.");
            await SellAsync(site, pair);
            pair.Till.Site.Time.Now += TimeSpan.FromDays(1);
        }

        // After a payment, nobody has to wait for tomorrow.
        await HandoverSite.UntilAsync(() => HasNumberAsync(pair, 6), 10, "Not renewed on the last day.");
        await site.Engine.ExecuteAsync(new RenewLicence(), Context(pair), Cancel);
        await HandoverSite.UntilAsync(() => HasNumberAsync(pair, 7), 10, "Not renewed at once.");
    }

    [Fact]
    public async Task A_site_sells_for_30_days_without_internet_and_goes_on_with_the_first_renewal_after_the_end()
    {
        await using var pair = await OpenAsync();
        var cloud = await CloudNode.StartAsync(Cloud(pair), Cancel);
        var address = cloud.Address;
        await using var site = await SiteNode.StartAsync(await PrepareAsync(pair, address), Cancel);
        await HandoverSite.UntilAsync(() => HasNumberAsync(pair, 1), 10, "There was no licence.");
        await pair.Cloud.ExecuteAsOwnerAsync("UPDATE issued_licences SET paid_until = '2027-12-31'");
        await cloud.DisposeAsync();

        for (var day = 0; day < 34; day++)
        {
            await SellAsync(site, pair);
            await CloseAsync(site, pair);
            pair.Till.Site.Time.Now += TimeSpan.FromDays(1);
        }

        pair.Till.Site.Time.Now += TimeSpan.FromDays(1);
        Assert.Equal("licence.ended", (await Assert.ThrowsAsync<CommandRefusedException>(() => SellAsync(site, pair))).Code);

        cloud = await CloudNode.StartAsync(Cloud(pair) with { Address = address.GetLeftPart(UriPartial.Authority) }, Cancel);
        await using (cloud)
        {
            await HandoverSite.UntilAsync(async () => await NumberAsync(pair) == 2, 30, "It was not renewed.");
            await HandoverSite.UntilAsync(async () => await TryAsync(() => SellAsync(site, pair)), 5, "The site does not sell again.");
            await HandoverSite.UntilAsync(async () => await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM documents") == 35, 30, "Some sales did not arrive.");
        }
    }

    [Fact]
    public async Task A_replaced_computer_gets_no_renewal_and_the_new_one_has_its_licence_before_it_starts()
    {
        await using var pair = await OpenAsync();
        await pair.SendAllAsync();
        await using var cloud = await CloudNode.StartAsync(Cloud(pair), Cancel);
        var old = await PrepareAsync(pair, cloud.Address);
        await using (await SiteNode.StartAsync(old, Cancel)) await HandoverSite.UntilAsync(() => HasNumberAsync(pair, 1), 10, "There was no licence.");
        await HandoverSite.UntilAsync(async () => await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM sync_sites WHERE is_complete = 1") == 1, 10, "Not complete.");

        var code = await CloudNode.ReplaceAsync(Cloud(pair), pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
        await Replacement(old with { DataFolder = Folder }, code).RunAsync(Cancel);
        Assert.Equal(1, await new RawDatabaseFile(Folder).ReadAsync("SELECT COUNT(*) FROM site_licence"));
        Assert.Equal(2, await NumberAsync(pair));

        // The old one has all its files, and its licence ends by itself.
        var secret = new SecretText((await File.ReadAllTextAsync(Path.Combine(old.DataFolder, "cloud-key"), Cancel)).Trim());
        using var line = new CloudConnection(cloud.Address, pair.Sender with { Key = secret });
        using var folder = App.Site.DataFolder.LookInto(old.DataFolder, null);
        using var computer = folder.ReadComputerKey();
        Assert.Equal("sync.replaced", (await Assert.ThrowsAsync<CloudRefusedException>(() => line.RenewLicenceAsync(computer.PublicKey, Cancel))).Code);

        // Without internet, the new one still sells.
        await using var site = await SiteNode.StartAsync(old with { DataFolder = Folder, Cloud = new Uri("http://127.0.0.1:9") }, Cancel);
        await SellAsync(site, pair);
    }

    [Fact]
    public async Task Support_enters_the_last_paid_day_and_stops_and_continues_the_renewal()
    {
        await using var pair = await OpenAsync();
        await using var cloud = await CloudNode.StartAsync(Cloud(pair), Cancel);
        var options = await PrepareAsync(pair, cloud.Address);
        await using var site = await SiteNode.StartAsync(options, Cancel);
        await HandoverSite.UntilAsync(() => HasNumberAsync(pair, 1), 10, "There was no licence.");
        await HandoverSite.UntilAsync(async () => await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM site_settings") > 0, 10, "Nothing was sent.");
        Assert.Matches("licence: (in its free days|paid until [-0-9]{10}), renewed", await ReadSitesAsync());

        // The same day twice is no mistake. A wrong year is one.
        var paid = DateOnly.FromDateTime(pair.Till.Site.Time.Now.UtcDateTime).AddDays(60);
        foreach (var _ in Enumerable.Range(0, 2)) Assert.Equal(new LicenceTerms(paid, false), await ChangeAsync(new ChangeLicence(paid, null)));
        Assert.Equal("licence.date-invalid", (await Assert.ThrowsAsync<CommandRefusedException>(() => ChangeAsync(new ChangeLicence(paid.AddYears(10), null)))).Code);

        Assert.Equal(new LicenceTerms(paid, true), await ChangeAsync(new ChangeLicence(null, true)));
        var said = await ReadSitesAsync();
        foreach (var part in new[] { $"licence: paid until {paid:yyyy-MM-dd}, renewed", ", valid until ", ", STOPPED by support" }) Assert.Contains(part, said, StringComparison.Ordinal);
        await site.Engine.ExecuteAsync(new RenewLicence(), Context(pair), Cancel);
        var secret = new SecretText((await File.ReadAllTextAsync(Path.Combine(options.DataFolder, "cloud-key"), Cancel)).Trim());
        using var line = new CloudConnection(cloud.Address, pair.Sender with { Key = secret });
        using var stranger = LicenceKey.Create();
        Assert.Equal("licence.stopped", (await Assert.ThrowsAsync<CloudRefusedException>(() => line.RenewLicenceAsync(stranger.PublicKey, Cancel))).Code);

        // What the site already has works until its end.
        await SellAsync(site, pair);
        Assert.Equal(1, await NumberAsync(pair));
        Assert.Equal(new LicenceTerms(paid, false), await ChangeAsync(new ChangeLicence(null, false)));
        await HandoverSite.UntilAsync(
            async () =>
            {
                await site.Engine.ExecuteAsync(new RenewLicence(), Context(pair), Cancel);
                return await NumberAsync(pair) > 1;
            },
            10, "It was not renewed again.");

        // The owner finds each change in the activity log.
        foreach (var (action, count) in new[] { ("licence.paid", 2), ("licence.stopped", 1), ("licence.continued", 1) })
            Assert.Equal(count, await pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM audit_entries WHERE action = '{action}' AND site_id = '{pair.Sender.SiteId}'"));

        Task<LicenceTerms> ChangeAsync(ChangeLicence change) => CloudNode.ChangeLicenceAsync(Cloud(pair), pair.Sender.BusinessId, pair.Sender.SiteId, change, Cancel);
        Task<string> ReadSitesAsync() => CloudNode.DescribeSitesAsync(Cloud(pair) with { Database = pair.Cloud.OwnerConnection }, Cancel);
    }

    [Fact]
    public async Task The_licence_of_a_site_that_does_not_exist_cannot_be_changed()
    {
        await using var pair = await SyncPair.OpenAsync(Server);
        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(
            () => CloudNode.ChangeLicenceAsync(Cloud(pair), Guid.NewGuid(), Guid.NewGuid(), new ChangeLicence(null, true), Cancel));
        Assert.Equal("settings.missing", refusal.Code);
        Assert.Equal(0, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM issued_licences"));
    }

    private async Task<SyncPair> OpenAsync()
    {
        var pair = await SyncPair.OpenAsync(Server);
        await pair.Till.Site.BecomeLiveAsync(Sample.Submission with { Mode = Engine.Core.Taxes.OperatingMode.Live, Registrations = new Dictionary<string, string> { ["1"] = "700001" } });
        return pair;
    }

    private CloudNodeOptions Cloud(SyncPair pair) => TestCloud.Options(pair) with { LicenceKey = new SecretText(_service.PrivateKey) };

    private async Task<SiteNodeOptions> PrepareAsync(SyncPair pair, Uri cloud)
    {
        var folder = pair.Till.Site.Raw.Folder;
        var key = await CloudNode.AllowAsync(Cloud(pair), pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
        await File.WriteAllTextAsync(Path.Combine(folder, "node-id"), $"{pair.Sender.NodeId}", Cancel);
        await File.WriteAllTextAsync(Path.Combine(folder, "cloud-key"), key.Reveal(), Cancel);
        return new SiteNodeOptions(folder)
        {
            Address = "http://127.0.0.1:0",
            Cloud = cloud,
            Modules = [new RestaurantModule()],
            Time = pair.Till.Site.Time,
            LicenceKeys = [_service.PublicKey],
            LicencePause = TimeSpan.FromMilliseconds(50),
            PinRounds = 10,
        };
    }

    private static Task<long> NumberAsync(SyncPair pair) => pair.Cloud.ReadAsync<long>("SELECT COALESCE(MAX(last_number), 0) FROM issued_licences");

    /// <summary>Whether a renewal is also kept at the site. The online service counts it a moment before its answer arrives there.</summary>
    private static async Task<bool> HasNumberAsync(SyncPair pair, long number) =>
        await NumberAsync(pair) == number && await pair.Till.Site.Raw.ReadAsync<long>("SELECT COUNT(*) FROM audit_entries WHERE action = 'licence.renewed'") == number;

    private static CommandContext Context(SyncPair pair) => pair.Till.Site.Context() with { OccurredAt = pair.Till.Site.Time.Now };

    private static Task<CompletedSale> SellAsync(SiteNode site, SyncPair pair) =>
        site.Engine.ExecuteAsync(new CompleteSale(pair.Till.Example(Till.Pay(PaymentMethod.Cash, 2_204))), Context(pair), Cancel);

    private static async Task CloseAsync(SiteNode site, SyncPair pair)
    {
        var till = pair.Till.Site;
        var open = await site.Queries.AskAsync(new ReadOpenDay(), new QueryContext(till.Business, till.Site, till.Device, till.User), Cancel);
        await site.Engine.ExecuteAsync(new CloseDay(open.BusinessDate, [.. open.Holders.Select(h => new CashCount(h.HolderId, 2_204))]), Context(pair), Cancel);
    }

    private static async Task<bool> TryAsync(Func<Task> work)
    {
        try
        {
            await work();
            return true;
        }
        catch (CommandRefusedException refusal) when (refusal.Code == "licence.ended")
        {
            return false;
        }
    }
}
