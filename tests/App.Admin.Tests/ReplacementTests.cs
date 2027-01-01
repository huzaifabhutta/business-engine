using System.Net.Http.Json;
using System.Text.Json;
using App.Cloud.Tests.Online;
using App.Cloud.Tests.Requests;
using App.Desk.Parts;
using App.Desk.Tests;
using App.Site;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Json;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;
using Microsoft.Data.Sqlite;
using Modules.Restaurant;

namespace App.Admin.Tests;

/// <summary>The main computer of a branch broke. A new one gets a licence key from support, and goes on with everything that the old one had sent.</summary>
public sealed class ReplacementTests(PostgresServer server) : IDisposable
{
    private const string Pin = "5937";
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("replaced-site-");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public async Task The_owner_types_the_licence_key_and_a_new_pin_and_works_on_with_every_record()
    {
        await using var cloud = await StartAsync();
        await using var admin = await TeamAtWork.StartAsync(cloud);
        await using var support = await admin.AddMemberAsync("Bilal", "Support");
        var (pair, key) = (cloud.Pair, await GiveKeyAsync(support, cloud));

        // The old computer may still work. It stops when the new one is connected, and not before.
        await pair.SendAllAsync();
        await using var site = await RunningSite.StartAsync(Options(cloud), _ => { }, Cancel);
        await using var owner = await Cashier.StartAsync(site.Node.Address);
        await owner.SeesAsync("Business profile, step 1 of 4");
        await owner.PressAsync(DeskKey.F2);
        await owner.TypeAsync(key);
        await owner.PressAsync(DeskKey.Enter);
        await owner.SeesAsync("Replace the main computer");
        Assert.Equal("sync.replaced", (await Assert.ThrowsAsync<RefusedException>(() => pair.Inbox.CheckSenderAsync(pair.Sender, Cancel))).Code);

        await owner.TypeAsync(Pin);
        await owner.PressAsync(DeskKey.Enter);
        await owner.TypeAsync("1111");
        await owner.PressAsync(DeskKey.Enter);
        await owner.SeesAsync("! The PINs do not match.");
        await FetchAsync(site, owner);

        // The backups of this computer have a key of their own.
        await owner.SeesAsync("== Recovery key ==");
        await owner.SeesAsync(await File.ReadAllTextAsync(Path.Combine(Folder, "recovery-key"), Cancel));
        await owner.WriteDownKeyAsync();

        // The program started again with the records, and this window is the first counter there. Nobody has to approve it.
        await owner.SignInAsync("Ayesha", Pin);
        foreach (var table in new[] { "documents", "document_lines", "document_payments", "document_tax", "orders", "cash_entries", "items", "jobs", "contacts", "restaurant_tables" })
            Assert.Equal((table, await CountAsync(pair.Till.Site.Raw.Folder, table)), (table, await CountAsync(Folder, table)));
        Assert.NotEqual(0, await CountAsync(Folder, "documents"));

        // What is sold now reaches the same business online, and what was sold before is there once.
        var device = Guid.Parse((await ReadTextAsync("SELECT device_id FROM devices WHERE station_code = '1'"))!);
        await site.Node.Engine.ExecuteAsync(
            new CompleteSale(pair.Till.Example(Till.Pay(PaymentMethod.Cash, 2_204))),
            new(Guid.NewGuid(), pair.Sender.BusinessId, pair.Sender.SiteId, device, pair.Till.Site.Staff[StaffRole.Operator], cloud.Time.Now), Cancel);
        var expected = await CountAsync(Folder, "documents");
        await HandoverSite.UntilAsync(async () => await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM documents") == expected, 10, "The new sale did not reach the cloud.");
        Assert.True((await admin.DoAsync("ReadBusiness", new { businessId = pair.Sender.BusinessId })).GetProperty("sites")[0].GetProperty("isConnected").GetBoolean());

        // It leaves the key of its backups with the service by itself. An admin can open a backup when this computer is gone too.
        var where = new { businessId = pair.Sender.BusinessId, siteId = pair.Sender.SiteId };
        await HandoverSite.UntilAsync(
            async () => (await admin.DoAsync("ReadBusiness", new { businessId = pair.Sender.BusinessId })).GetProperty("sites")[0].GetProperty("hasRecoveryKey").GetBoolean(), 10,
            "The recovery key did not reach the cloud.");
        var recovery = Assert.Single((await admin.DoAsync("ShowRecoveryKeys", where)).EnumerateArray()).GetProperty("key").GetString();
        Assert.Equal(await File.ReadAllTextAsync(Path.Combine(Folder, "recovery-key"), Cancel), recovery);

        // The empty database from before is not taken for the one of the sandbox.
        Assert.False(Directory.Exists(Path.Combine(Folder, "test")));
        Assert.Single(Directory.GetDirectories(Folder, "before-*"));
        foreach (var file in new[] { "replacement", "cloud-key-prepared", "going-live", "site.db.download" }) Assert.False(File.Exists(Path.Combine(Folder, file)), $"{file} is still there.");
    }

    [Fact]
    public async Task A_computer_that_was_switched_off_before_the_end_goes_on_without_the_key()
    {
        await using var cloud = await StartAsync();
        await using var admin = await TeamAtWork.StartAsync(cloud);
        var key = await GiveKeyAsync(admin, cloud);
        await using (var first = await RunningSite.StartAsync(Options(cloud), _ => { }, Cancel))
        {
            Assert.Equal("None", (await LookAsync(first)).GetProperty("step").GetString());
            Assert.Equal("connection.code-wrong", await RefusalAsync(first, "/screens/connection/records", new { pin = Pin, deviceKey = new string('k', 64) }));
            await SendAsync(first, "/screens/connection", new { code = key });
            Assert.Equal("WaitsForPin", (await LookAsync(first)).GetProperty("step").GetString());
            Assert.Equal("pin.invalid", await RefusalAsync(first, "/screens/connection/records", new { pin = "12", deviceKey = new string('k', 64) }));
        }

        await using var again = await RunningSite.StartAsync(Options(cloud), _ => { }, Cancel);
        await using var owner = await Cashier.StartAsync(again.Node.Address);
        await owner.SeesAsync("Replace the main computer");
        await FetchAsync(again, owner);
        await owner.WriteDownKeyAsync();
        await owner.SignInAsync("Ayesha", Pin);
        Assert.Equal(await CountAsync(cloud.Pair.Till.Site.Raw.Folder, "documents"), await CountAsync(Folder, "documents"));
        Assert.Equal("None", (await LookAsync(again)).GetProperty("step").GetString());
    }

    [Fact]
    public async Task A_computer_in_use_gets_its_records_back_from_the_online_copy_and_so_does_a_damaged_one()
    {
        await using var cloud = await StartAsync();
        await using var admin = await TeamAtWork.StartAsync(cloud);
        var store = new MemoryStore();
        long expected;
        await using (var first = await RunningSite.StartAsync(Options(cloud), _ => { }, Cancel))
        {
            await SendAsync(first, "/screens/connection", new { code = await GiveKeyAsync(admin, cloud) });
            await GetRecordsAsync(first);
            expected = await CountAsync(Folder, "documents");

            // The key of another branch is refused, and stays good for its own computer.
            var other = await admin.AddAsync();
            Assert.Equal("connection.other-branch", await RefusalAsync(first, "/screens/connection", new { code = other.Key }));
            Assert.Equal("None", (await LookAsync(first)).GetProperty("step").GetString());

            await SendAsync(first, "/screens/connection", new { code = await GiveKeyAsync(admin, cloud) });
            Assert.Equal(expected, await CountAsync(Folder, "documents"));
            await GetRecordsAsync(first);
            Assert.Equal(expected, await CountAsync(Folder, "documents"));
        }

        await DamagedFile.MakeAsync(Path.Combine(Folder, "site.db"));
        await using var again = await RunningSite.StartAsync(Options(cloud), _ => { }, Cancel);
        Assert.NotNull(again.Node.Damage);
        await using var owner = await Cashier.StartAsync(again.Node.Address, store);
        await owner.SeesAsync("Selling has stopped.");
        await owner.PressAsync(DeskKey.Enter);
        await owner.SeesAsync("== The records are damaged ==");

        // The online copy comes first, because it is newer than every backup.
        await owner.SeesAsync("It has the newest records. Support gives you a licence key for it.");
        await owner.PressAsync(DeskKey.Enter);
        await owner.SeesAsync("== Licence key ==");
        await owner.TypeAsync(await GiveKeyAsync(admin, cloud));
        await owner.PressAsync(DeskKey.Enter);
        await owner.SeesAsync("== Get records from the online copy ==");
        await FetchAsync(again, owner);
        await owner.SignInAsync("Ayesha", Pin);
        Assert.Null(again.Node.Damage);
        Assert.Equal(expected, await CountAsync(Folder, "documents"));

        // What was there each time is kept for support.
        Assert.Equal(3, Directory.GetDirectories(Folder, "before-*").Length);
    }

    [Fact]
    public async Task A_branch_that_never_sent_all_its_records_cannot_be_replaced()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        var added = await admin.AddAsync();
        var question = new { businessId = added.Business, siteId = added.Site };
        Assert.Equal("sync.unknown-site", await admin.RefusalAsync("ReplaceComputer", question));
        Assert.Equal("connection.in-use", await admin.RefusalAsync("CreateKey", new { businessId = cloud.Pair.Sender.BusinessId, siteId = cloud.Pair.Sender.SiteId }));
    }

    private string Folder => Path.Combine(_folder.FullName, "main");

    private static async Task<string> GiveKeyAsync(TeamAtWork by, OnlineCloud cloud) =>
        TeamAtWork.Read(await by.DoAsync("ReplaceComputer", new { businessId = cloud.Pair.Sender.BusinessId, siteId = cloud.Pair.Sender.SiteId })).Key;

    /// <summary>Types the new PIN twice, and waits until the program started again with all records.</summary>
    private static async Task FetchAsync(RunningSite site, Cashier owner)
    {
        var empty = site.Node;
        for (var i = 0; i < 2; i++)
        {
            await owner.TypeAsync(Pin);
            await owner.PressAsync(DeskKey.Enter);
        }

        await HandoverSite.UntilAsync(() => Task.FromResult(!ReferenceEquals(empty, site.Node)), 30, "The records never came.");
    }

    /// <summary>The same without a window.</summary>
    private static async Task GetRecordsAsync(RunningSite site)
    {
        var before = site.Node;
        await SendAsync(site, "/screens/connection/records", new { pin = Pin, deviceKey = new string('k', 64) });
        await HandoverSite.UntilAsync(() => Task.FromResult(!ReferenceEquals(before, site.Node)), 30, "The records never came.");
    }

    private static async Task<JsonElement> LookAsync(RunningSite site)
    {
        using var http = new HttpClient { BaseAddress = site.Node.Address };
        return await http.GetFromJsonAsync<JsonElement>("/screens/connection", Cancel);
    }

    private static async Task SendAsync(RunningSite site, string address, object content)
    {
        using var http = new HttpClient { BaseAddress = site.Node.Address };
        using var answer = await http.PostAsJsonAsync(address, content, EngineJson.Options, Cancel);
        Assert.True(answer.IsSuccessStatusCode, await answer.Content.ReadAsStringAsync(Cancel));
    }

    private static async Task<string?> RefusalAsync(RunningSite site, string address, object content)
    {
        using var http = new HttpClient { BaseAddress = site.Node.Address };
        using var answer = await http.PostAsJsonAsync(address, content, EngineJson.Options, Cancel);
        return (await answer.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("code").GetString();
    }

    private static async Task<long> CountAsync(string folder, string table)
    {
        await using var connection = new SqliteConnection($"Data Source={Path.Combine(folder, "site.db")};Pooling=False");
        await connection.OpenAsync(Cancel);
        await using var command = new SqliteCommand($"SELECT COUNT(*) FROM {table}", connection);
        return (long)(await command.ExecuteScalarAsync(Cancel))!;
    }

    private async Task<string?> ReadTextAsync(string sql)
    {
        await using var connection = new SqliteConnection($"Data Source={Path.Combine(Folder, "site.db")};Pooling=False");
        await connection.OpenAsync(Cancel);
        await using var command = new SqliteCommand(sql, connection);
        return $"{await command.ExecuteScalarAsync(Cancel)}";
    }

    /// <summary>A branch that sold for some time and sent everything.</summary>
    private Task<OnlineCloud> StartAsync() => OnlineCloud.StartAsync(server, prepare: async till =>
    {
        await till.Site.BecomeLiveAsync(Sample.Submission with { Mode = Engine.Core.Taxes.OperatingMode.Live, Registrations = new Dictionary<string, string> { ["1"] = "700001" } });
        await MixedWork.DineAsync(till);
        await MixedWork.InvoiceAsync(till);
    });

    private SiteNodeOptions Options(OnlineCloud cloud) => new(Folder)
    {
        Address = "http://127.0.0.1:0",
        Cloud = cloud.Node.Address,
        Time = cloud.Time,
        PinRounds = 10,
        Modules = [new RestaurantModule()],
        Connectors = TestSite.Connectors,
    };
}
