using Engine.Contracts.Security;
using Engine.Core.Licences;
using Engine.Core.Refusals;
using Engine.Runtime.Licences;
using Engine.Storage.Sync;
using Engine.Storage.Tests.Sync;

namespace Engine.Storage.Tests.Licences;

public sealed class CloudLicenceTests(PostgresServer server) : IDisposable
{
    private readonly LicenceKey _service = LicenceKey.Create();
    private readonly LicenceKey _computer = LicenceKey.Create();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _service.Dispose();
        _computer.Dispose();
    }

    [Fact]
    public async Task The_free_days_begin_with_the_first_real_sales_and_not_with_the_tests()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var now = pair.Till.Site.Time.Now;
        for (var month = 0; month < 3; month++)
        {
            pair.Till.Site.Time.Now = now.AddDays(month * 30);
            var tested = await RenewAsync(pair);
            Assert.Equal((month + 1L, now.AddDays((month * 30) + 35)), (tested.Number, tested.ValidUntil));
        }

        await pair.SendAllAsync();
        now = pair.Till.Site.Time.Now;
        await RenewAsync(pair);
        Assert.Equal($"{DateOnly.FromDateTime(now.UtcDateTime).AddDays(30):yyyy-MM-dd}", await pair.Cloud.ReadAsync<string>("SELECT paid_until FROM issued_licences"));

        // Asking again gives no more free days.
        pair.Till.Site.Time.Now = now.AddDays(20);
        Assert.Equal(new DateTimeOffset(now.UtcDateTime.Date.AddDays(38), TimeSpan.Zero), (await RenewAsync(pair)).ValidUntil);
        pair.Till.Site.Time.Now = now.AddDays(39);
        Assert.Equal("licence.unpaid", await RefusalAsync(pair));
    }

    [Fact]
    public async Task The_first_computer_that_asks_is_the_one_of_the_site_until_support_gives_a_new_key()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await RenewAsync(pair);
        using var other = LicenceKey.Create();
        Assert.Equal("licence.other-computer", await RefusalAsync(pair, other.PublicKey));
        Assert.Equal(2, (await RenewAsync(pair)).Number);

        await pair.Inbox.AllowAsync(pair.Sender.BusinessId, pair.Sender.SiteId, SyncPair.Key, Cancel);
        await Service(pair).RenewAsync(pair.Sender, other.PublicKey, Cancel);
        Assert.Equal("licence.other-computer", await RefusalAsync(pair));
    }

    [Fact]
    public async Task Nobody_gets_a_licence_who_is_stopped_or_a_stranger_or_asks_without_a_key_of_a_computer()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        foreach (var wrong in new[] { string.Empty, "abc", new string('A', 1_000), _computer.PublicKey[1..] }) Assert.Equal("request.invalid", await RefusalAsync(pair, wrong));
        var stranger = pair.Sender with { Key = new SecretText(new string('x', 64)) };
        Assert.Equal("sync.unknown-site", (await Assert.ThrowsAsync<RefusedException>(() => Service(pair).RenewAsync(stranger, _computer.PublicKey, Cancel))).Code);
        var without = new CloudLicences(pair.CloudDatabase, null, pair.Till.Site.Time);
        Assert.Equal("licence.not-used", (await Assert.ThrowsAsync<RefusedException>(() => without.RenewAsync(pair.Sender, _computer.PublicKey, Cancel))).Code);

        await RenewAsync(pair);
        await pair.Cloud.ExecuteAsOwnerAsync("UPDATE issued_licences SET is_stopped = 1");
        Assert.Equal("licence.stopped", await RefusalAsync(pair));
        await pair.Cloud.ExecuteAsOwnerAsync("UPDATE issued_licences SET is_stopped = 0");
        Assert.Equal(2, (await RenewAsync(pair)).Number);
    }

    [Fact]
    public async Task Questions_at_the_same_time_get_different_numbers()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var licences = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => RenewAsync(pair)));
        Assert.Equal(Enumerable.Range(1, 8).Select(n => (long)n), licences.Select(l => l.Number).Order());
    }

    private CloudLicences Service(SyncPair pair) => new(pair.CloudDatabase, new SecretText(_service.PrivateKey), pair.Till.Site.Time);

    private async Task<Licence> RenewAsync(SyncPair pair) => new LicenceGuard([_service.PublicKey], _computer.PublicKey)
        .Check(await Service(pair).RenewAsync(pair.Sender, _computer.PublicKey, Cancel), pair.Sender.BusinessId, pair.Sender.SiteId);

    private async Task<string> RefusalAsync(SyncPair pair, string? computer = null) =>
        (await Assert.ThrowsAsync<RefusedException>(() => Service(pair).RenewAsync(pair.Sender, computer ?? _computer.PublicKey, Cancel))).Code;
}
