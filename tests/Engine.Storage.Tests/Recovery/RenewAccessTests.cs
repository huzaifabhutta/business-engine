using Engine.Contracts.Security;
using Engine.Runtime.Recovery;
using Engine.Runtime.Security;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Recovery;

public sealed class RenewAccessTests(PostgresServer server)
{
    private static readonly SecretText NewKey = new(new string('n', 64));
    private static readonly SecretText NewPin = new("73164208");

    [Theory, OnEachDatabase]
    public async Task The_owner_gets_in_with_the_new_pin_and_the_old_pin_key_and_sessions_end(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var before = await till.SendAsync(new SignIn(TestSite.OwnerPin));
        Assert.Equal(SignInStatus.SignedIn, before.Status);
        var renewed = await till.SendAsync(new RenewAccess(null, NewKey, NewPin));
        Assert.Equal((till.Site.Device, "1"), (renewed.DeviceId, renewed.StationCode));

        Assert.NotEqual(SignInStatus.SignedIn, (await till.SendAsync(new SignIn(TestSite.OwnerPin))).Status);
        Assert.Equal(SignInStatus.SignedIn, (await till.SendAsync(new SignIn(NewPin))).Status);
        Assert.Null(await till.ReadAsync(t => t.Staff.FindSessionAsync(LongSecret.Hash(before.Code!), CancellationToken.None)));
        var device = await till.ReadAsync(t => t.Devices.FindAsync(till.Site.Device, CancellationToken.None));
        Assert.Equal((LongSecret.Hash(NewKey), "1"), (device!.KeyHash, device.StationCode));

        // Everyone can see later that it happened, and nobody finds the secrets.
        Assert.Equal(1, await till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM audit_entries WHERE action = 'site.access-renewed'"));
        if (kind == DatabaseKind.Sqlite)
        {
            var everything = await till.Site.Raw.ReadEverythingAsync();
            Assert.DoesNotContain(NewKey.Reveal(), everything, StringComparison.Ordinal);
            Assert.DoesNotContain(NewPin.Reveal(), everything, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Only_a_counter_that_exists_can_be_connected()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        Assert.Equal("device.unknown", await till.RefusalAsync(new RenewAccess("7", NewKey, NewPin)));
        await using var empty = await TestSite.CreateAsync(DatabaseKind.Sqlite, server);
        Assert.Equal("settings.missing", await empty.RefusalAsync(new RenewAccess(null, NewKey, NewPin)));
    }
}
