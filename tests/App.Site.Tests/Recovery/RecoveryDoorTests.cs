using System.Net.Http.Json;
using System.Text.Json;
using App.Site.Recovery;
using App.Site.Sharing;
using Engine.Contracts.Cash;
using Engine.Contracts.Sales;
using Engine.Storage;
using Engine.Storage.Backups;

namespace App.Site.Tests.Recovery;

/// <summary>What the Windows app asks to restore a backup, without any command that somebody has to type.</summary>
public sealed class RecoveryDoorTests
{
    private static readonly string Device = new('d', 64);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_owner_goes_back_to_a_backup_and_everybody_works_on_with_it()
    {
        await using var node = await TestNode.OpenAsync();
        var kept = await SellAsync(node);
        var file = await SiteWork.BackUpAsync(node);
        for (var i = 0; i < 3; i++) await SellAsync(node);

        var content = await AskAsync(node, RecoveryDoor.LookAddress, new { file });
        Assert.Equal((3, false), (content.GetProperty("lostInvoices").GetInt32(), content.GetProperty("hasOnlineCopy").GetBoolean()));
        Assert.Equal(4, await CountAsync(node));

        Assert.Equal("pin.wrong", await RefusalAsync(node, RecoveryDoor.RestoreAddress, new { file, pin = "11112222", deviceKey = Device }));
        await RestoreAsync(node, new { file, pin = TestNode.OwnerPin.Reveal(), deviceKey = node.Counter.Key.Reveal() });
        Assert.Equal(kept, Assert.Single(await SalesAsync(node)));

        // What was there before is kept, and so are the other backups.
        var before = Assert.Single(Directory.GetDirectories(node.Folder, "before-*"));
        Assert.True(File.Exists(Path.Combine(before, "site.db")));
        Assert.True(File.Exists(file));
        await SellAsync(node);
        Assert.Equal(2, await CountAsync(node));
    }

    [Fact]
    public async Task Wrong_PINs_are_slowed_down_and_the_recovery_key_needs_the_right_one()
    {
        await using var node = await TestNode.OpenAsync();
        var shown = await AskAsync(node, RecoveryDoor.KeyAddress, new { pin = TestNode.OwnerPin.Reveal() });
        Assert.Equal(await File.ReadAllTextAsync(Path.Combine(node.Folder, "recovery-key"), Cancel), shown.GetProperty("key").GetString());

        // The PIN of somebody else who works here is not enough.
        Assert.Equal("pin.wrong", await RefusalAsync(node, RecoveryDoor.KeyAddress, new { pin = TestNode.OperatorPin.Reveal() }));
        for (var i = 0; i < 4; i++) Assert.Equal("pin.wrong", await RefusalAsync(node, RecoveryDoor.KeyAddress, new { pin = "11112222" }));
        Assert.Equal("pin.locked", await RefusalAsync(node, RecoveryDoor.KeyAddress, new { pin = TestNode.OwnerPin.Reveal() }));
    }

    [Fact]
    public async Task What_cannot_be_used_is_refused_and_the_records_stay()
    {
        await using var node = await TestNode.OpenAsync();
        await SellAsync(node);
        var good = await SiteWork.BackUpAsync(node);
        var cut = Path.Combine(node.Folder, "cut.engine");
        await File.WriteAllBytesAsync(cut, (await File.ReadAllBytesAsync(good, Cancel))[..^30], Cancel);

        await RefusedAsync(cut, null, "backup.incomplete");
        await RefusedAsync(Path.Combine(node.Folder, "nothing"), null, "backup.not-readable");

        // From a computer of another branch, which has another key.
        await using var other = await TestNode.OpenAsync();
        await SellAsync(other);
        var foreign = await SiteWork.BackUpAsync(other);
        await File.WriteAllTextAsync(Path.Combine(node.Folder, "recovery-key"), RecoveryKey.Create(new SystemSecretSource()).Text.Reveal(), Cancel);
        await RefusedAsync(foreign, null, "backup.wrong-key");
        await RefusedAsync(foreign, RecoveryKey.Create(new SystemSecretSource()).Text.Reveal(), "backup.wrong-key");
        await RefusedAsync(foreign, SiteWork.Key.Text.Reveal(), "backup.other-branch");

        Assert.Equal(1, await CountAsync(node));
        Assert.Empty(Directory.GetDirectories(node.Folder, "before-*"));
        Assert.False(File.Exists(Path.Combine(node.Folder, "site.db.next")));

        async Task RefusedAsync(string file, string? key, string code)
        {
            Assert.Equal(code, await RefusalAsync(node, RecoveryDoor.LookAddress, new { file, key }));
            Assert.Equal(code, await RefusalAsync(node, RecoveryDoor.RestoreAddress, new { file, key, pin = TestNode.OwnerPin.Reveal(), deviceKey = Device }));
        }
    }

    [Fact]
    public async Task Damaged_records_are_replaced_by_the_last_backup_without_anybody_signed_in()
    {
        await using var node = await TestNode.OpenAsync();
        await SellAsync(node);
        await SiteWork.BackUpAsync(node);
        await node.RestartAsync(() => File.WriteAllBytesAsync(Path.Combine(node.Folder, "site.db"), new byte[50_000], Cancel));
        Assert.NotNull(node.Node.Damage);

        var file = (await AskAsync(node, RecoveryDoor.Address, null)).GetProperty("backups")[0].GetProperty("file").GetString();
        Assert.Equal(JsonValueKind.Null, (await AskAsync(node, RecoveryDoor.LookAddress, new { file })).GetProperty("lostInvoices").ValueKind);
        Assert.Equal("pin.wrong", await RefusalAsync(node, RecoveryDoor.RestoreAddress, new { file, pin = "11112222", deviceKey = Device }));
        Assert.Equal("site.damaged", await RefusalAsync(node, RecoveryDoor.KeyAddress, new { pin = TestNode.OwnerPin.Reveal() }));
        await RestoreAsync(node, new { file, pin = TestNode.OwnerPin.Reveal(), deviceKey = node.Counter.Key.Reveal() });
        Assert.Null(node.Node.Damage);
        Assert.Equal(1, await CountAsync(node));
    }

    [Fact]
    public async Task A_new_computer_takes_a_backup_with_the_typed_key_and_becomes_the_counter()
    {
        await using var node = await TestNode.OpenAsync();
        await SellAsync(node);
        var file = await SiteWork.BackUpAsync(node);
        var key = await File.ReadAllTextAsync(Path.Combine(node.Folder, "recovery-key"), Cancel);
        var folder = Directory.CreateTempSubdirectory("engine-new");
        await using (var fresh = await RunningSite.StartAsync(node.Options() with { DataFolder = folder.FullName }, _ => { }, Cancel))
        {
            var first = fresh.Node;
            Assert.Equal("backup.wrong-key", await RefusalAsync(first.Address, RecoveryDoor.LookAddress, new { file }));
            Assert.Equal($"{node.Site}", (await AskAsync(first.Address, RecoveryDoor.LookAddress, new { file, key })).GetProperty("siteId").GetString(), ignoreCase: true);
            Assert.Equal("pin.wrong", await RefusalAsync(first.Address, RecoveryDoor.RestoreAddress, new { file, key, pin = "11112222", deviceKey = Device }));
            await AskAsync(first.Address, RecoveryDoor.RestoreAddress, new { file, key = key.ToLowerInvariant(), pin = TestNode.OwnerPin.Reveal(), deviceKey = Device });
            await UntilAsync(() => !ReferenceEquals(first, fresh.Node));

            var device = (await AskAsync(fresh.Node.Address, Registration.SiteRegistration.DeviceAddress, new { deviceKey = Device })).GetProperty("deviceId").GetString();
            Assert.Equal($"{node.Counter.Device}", device, ignoreCase: true);
            Assert.Equal(key, await File.ReadAllTextAsync(Path.Combine(folder.FullName, "recovery-key"), Cancel));
        }

        folder.Delete(recursive: true);
    }

    [Fact]
    public async Task Nobody_in_the_network_can_ask_for_any_of_it()
    {
        await using var node = await TestNode.OpenAsync();
        node.Change = options => options with { ReadNetworks = () => ["[::1]"] };
        await node.RestartAsync();
        await node.Counter.SendAsync(new ShareOverNetwork(true));
        await UntilAsync(() => node.Node.AddressForOthers is not null);
        foreach (var address in new[] { RecoveryDoor.Address, RecoveryDoor.LookAddress, RecoveryDoor.RestoreAddress, RecoveryDoor.KeyAddress })
        {
            using var network = new HttpClientHandler { ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator };
            using var http = new HttpClient(network) { BaseAddress = new Uri(node.Node.AddressForOthers!) };
            using var answer = await http.PostAsJsonAsync(address, new { pin = TestNode.OwnerPin.Reveal() }, Cancel);
            Assert.False(answer.IsSuccessStatusCode, address);
        }
    }

    private static async Task RestoreAsync(TestNode node, object asked)
    {
        var before = node.Node;
        await AskAsync(node, RecoveryDoor.RestoreAddress, asked);
        await UntilAsync(() => !ReferenceEquals(before, node.Node));
    }

    private static async Task UntilAsync(Func<bool> isDone)
    {
        for (var i = 0; !isDone(); i++)
        {
            Assert.True(i < 600, "It never happens.");
            await Task.Delay(50, Cancel);
        }
    }

    private static Task<JsonElement> AskAsync(TestNode node, string address, object? asked) => AskAsync(node.Node.Address, address, asked);

    private static async Task<JsonElement> AskAsync(Uri site, string address, object? asked)
    {
        var (isGood, answer) = await CallAsync(site, address, asked);
        Assert.True(isGood, $"{answer}");
        return answer;
    }

    private static Task<string?> RefusalAsync(TestNode node, string address, object asked) => RefusalAsync(node.Node.Address, address, asked);

    private static async Task<string?> RefusalAsync(Uri site, string address, object asked)
    {
        var (isGood, answer) = await CallAsync(site, address, asked);
        Assert.False(isGood, $"{answer}");
        return answer.GetProperty("code").GetString();
    }

    private static async Task<(bool IsGood, JsonElement Answer)> CallAsync(Uri site, string address, object? asked)
    {
        using var http = new HttpClient { BaseAddress = site };
        using var answer = asked is null ? await http.GetAsync(address, Cancel) : await http.PostAsJsonAsync(address, asked, Cancel);
        return (answer.IsSuccessStatusCode, await answer.Content.ReadFromJsonAsync<JsonElement>(Cancel));
    }

    private static async Task<string[]> SalesAsync(TestNode node) =>
        [.. (await node.Counter.AskAsync(new ListSales((await node.Counter.AskAsync(new ReadOpenDay())).BusinessDate))).Select(s => s.InvoiceNumber)];

    private static async Task<int> CountAsync(TestNode node) => (await SalesAsync(node)).Length;

    private static Task<string> SellAsync(TestNode node) => SiteRestoreTests.SellAsync(node);
}
