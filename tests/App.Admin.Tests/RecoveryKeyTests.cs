using App.Cloud.Tests.Online;
using Engine.Contracts.Security;
using Engine.Runtime.Security;
using Engine.Storage;
using Engine.Storage.Backups;
using Engine.Storage.Tests;
using Engine.Sync;

namespace App.Admin.Tests;

/// <summary>What opens the backups of a branch is also kept online, and only an admin can see it.</summary>
public sealed class RecoveryKeyTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_admin_sees_the_newest_key_first_and_the_older_ones_that_older_files_need_and_each_look_is_noted()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        await using var support = await admin.AddMemberAsync("Bilal", "Support");
        var where = new { businessId = cloud.Pair.Sender.BusinessId, siteId = cloud.Pair.Sender.SiteId };
        Assert.Equal("backup.no-key", await admin.RefusalAsync("ShowRecoveryKeys", where));
        var (first, second) = (Create(), Create());
        using (var branch = new CloudConnection(cloud.Node.Address, cloud.Pair.Sender))
        {
            await branch.KeepRecoveryKeyAsync(first.Text, Cancel);
            cloud.Time.Now += TimeSpan.FromDays(1);
            await branch.KeepRecoveryKeyAsync(second.Text, Cancel);

            // The same key comes every day, and stays as old as it is.
            cloud.Time.Now += TimeSpan.FromHours(3);
            await branch.KeepRecoveryKeyAsync(first.Text, Cancel);
        }

        // A day has passed, and nobody stays signed in that long.
        await admin.SignInAsync();
        await support.SignInAsync();
        var shown = (await admin.DoAsync("ShowRecoveryKeys", where)).EnumerateArray().Select(k => k.GetProperty("key").GetString());
        Assert.Equal([second.Text.Reveal(), first.Text.Reveal()], shown);
        Assert.Equal("permission.missing", await support.RefusalAsync("ShowRecoveryKeys", where));
        var noted = (await admin.DoAsync("ListActions")).EnumerateArray().Where(a => a.GetProperty("action").GetString() == "recovery-key.shown").ToArray();
        Assert.Equal("Huma", Assert.Single(noted).GetProperty("who").GetString());
        Assert.DoesNotContain(second.Text.Reveal(), noted[0].ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_copy_of_the_online_database_does_not_show_the_key()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        var key = Create();
        using (var branch = new CloudConnection(cloud.Node.Address, cloud.Pair.Sender)) await branch.KeepRecoveryKeyAsync(key.Text, Cancel);
        var row = await cloud.Pair.Cloud.ReadAsync<string>("SELECT site_recovery_keys::text FROM site_recovery_keys");
        var plain = Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(key.Text.Reveal()));
        Assert.DoesNotContain(key.Text.Reveal(), row, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(plain, row, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Something_else_or_another_sender_is_refused()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var branch = new CloudConnection(cloud.Node.Address, cloud.Pair.Sender);
        Assert.Equal("request.invalid", (await Assert.ThrowsAsync<CloudRefusedException>(() => branch.KeepRecoveryKeyAsync(new SecretText("no key"), Cancel))).Code);
        using var stranger = new CloudConnection(cloud.Node.Address, cloud.Pair.Sender with { Key = LongSecret.Create(new SystemSecretSource()) });
        await Assert.ThrowsAsync<CloudRefusedException>(() => stranger.KeepRecoveryKeyAsync(Create().Text, Cancel));
        Assert.Equal(0, await cloud.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM site_recovery_keys"));
    }

    private static RecoveryKey Create() => RecoveryKey.Create(new SystemSecretSource());
}
