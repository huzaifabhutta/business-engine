using App.Site.Live.Tests;
using App.Site.Practice;
using App.Site.Sharing;
using App.Site.Tests;
using App.Site.Tests.Taxes;
using Engine.Contracts.Items;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Runtime.Items;
using Engine.Storage.Tests;

namespace App.Site.Sandbox.Tests;

/// <summary>New people practise in the test database of a live site, while the others sell.</summary>
public sealed class TestDatabaseTests
{
    private const string Documents = "SELECT CAST(COUNT(*) AS TEXT) FROM documents";

    [Fact]
    public async Task While_a_site_is_testing_there_is_no_second_test_database()
    {
        await using var node = await TestNode.OpenAsync();
        Assert.Equal(TestDatabaseState.Only, (await node.Counter.AskAsync(new ReadTestDatabase())).State);
        Assert.Equal("testing.only", (await node.Counter.RefusalAsync(new OpenTestDatabase(true))).Code);
    }

    [Fact]
    public async Task It_opens_at_its_own_address_and_a_sale_there_is_never_a_real_one()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await LiveAsync(service);
        await SiteWork.WaitAsync(node, (await LiveSite.SellAsync(node)).SaleId, TaxStatus.Issued);
        var received = service.Received.Length;
        using var practice = await OpenAsync(node);

        await SellAsync(node, practice);
        Assert.Equal(("1", "1"), (await node.ReadTextAsync(Documents), await node.ReadTextAsync(Documents, "test/site.db")));
        Assert.Equal("0", await node.ReadTextAsync($"{Documents} WHERE is_test_mode = 0", "test/site.db"));

        // Its receipt waits for nothing, and it can neither go live nor get a number.
        Assert.False((await practice.AskAsync(new ReadTaxBacklog())).IsConnected);
        Assert.Equal("tax.live-elsewhere", (await practice.RefusalAsync(LiveSite.Command)).Code);
        Assert.Equal("tax.connector-missing", (await practice.RefusalAsync(new SaveTaxConnection(LiveSite.Command.Registrations, Sample.Submission.Classifications))).Code);
        await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        Assert.Equal(received, service.Received.Length);
    }

    [Fact]
    public void The_sandbox_is_found_one_port_after_the_real_one() => Assert.Equal(8001, new SiteNodeOptions("unused").TestPort(8000));

    [Fact]
    public async Task A_business_that_went_live_without_the_tax_authority_has_a_sandbox_too()
    {
        await using var node = await TestNode.OpenAsync();
        await UseFreePortAsync(node);
        await LiveSite.ConfirmRatesAsync(node);
        await LiveSite.GoLiveAsync(node, new GoLive(new Dictionary<string, string>(), IsConnected: false));
        await node.Counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
        using var practice = await OpenAsync(node);

        await SellAsync(node, practice);

        Assert.True((await practice.AskAsync(new ReadTaxConnection())).IsTest);
        Assert.False((await node.Counter.AskAsync(new ReadTaxConnection())).IsTest);
        Assert.Equal("0", await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM documents"));
        Assert.Equal("1", await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM documents WHERE is_test_mode = 1", "test/site.db"));
    }

    [Fact]
    public async Task It_stays_open_after_a_restart_until_someone_closes_it_and_selling_goes_on()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await LiveAsync(service);
        using (await OpenAsync(node)) await node.RestartAsync();
        var open = await WaitAsync(node, TestDatabaseState.Open);
        await node.Counter.SendAsync(new OpenTestDatabase(false));
        await WaitAsync(node, TestDatabaseState.Closed);
        using var http = new HttpClient();
        await Assert.ThrowsAsync<HttpRequestException>(() => http.GetAsync(new Uri(open.Address!), TestContext.Current.CancellationToken));
        await LiveSite.SellAsync(node);
        await node.RestartAsync();
        Assert.Equal(TestDatabaseState.Closed, (await node.Counter.AskAsync(new ReadTestDatabase())).State);
    }

    [Fact]
    public async Task Each_time_it_opens_it_has_the_present_items_and_nothing_that_was_tried_out_before()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await LiveAsync(service);
        using (var before = await OpenAsync(node))
        {
            Assert.Equal("Tea", Assert.Single(await before.AskAsync(new ListItems())).Name);
            await SellAsync(node, before);
        }

        await node.Counter.SendAsync(new SaveItem(node.Tea with { Name = "Green tea" }));
        await node.Counter.SendAsync(new OpenTestDatabase(false));
        using var practice = await OpenAsync(node);
        Assert.Equal("Green tea", Assert.Single(await practice.AskAsync(new ListItems())).Name);
        Assert.Equal("0", await node.ReadTextAsync(Documents, "test/site.db"));

        // What was there is set aside, not lost: the sale before going live, and the one after it.
        var aside = Directory.GetDirectories(Path.Combine(node.Folder, "test"), "before-*").Select(d => Path.Combine("test", Path.GetFileName(d), "site.db")).ToArray();
        Assert.Equal(["1", "1"], await Task.WhenAll(aside.Select(file => node.ReadTextAsync(Documents, file))));
    }

    [Fact]
    public async Task A_computer_without_test_records_makes_them_from_the_present_settings()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await LiveAsync(service);
        using (await OpenAsync(node))
        {
            await node.RestartAsync(() =>
            {
                Directory.Move(Path.Combine(node.Folder, "test"), Path.Combine(node.Folder, "elsewhere"));
                return Task.CompletedTask;
            });
        }

        await WaitAsync(node, TestDatabaseState.Open);
        using var practice = await SignInAsync(node);
        Assert.Equal("Tea", Assert.Single(await practice.AskAsync(new ListItems())).Name);
    }

    [Fact]
    public async Task A_damaged_test_database_never_stops_the_real_one_and_opening_it_again_mends_it()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await LiveAsync(service);
        using (await OpenAsync(node))
            await node.RestartAsync(() => File.WriteAllTextAsync(Path.Combine(node.Folder, "test", "site.db"), new string('x', 9_000), TestContext.Current.CancellationToken));
        await WaitAsync(node, TestDatabaseState.Failed);
        await LiveSite.SellAsync(node);
        await node.Counter.SendAsync(new OpenTestDatabase(true));
        await WaitAsync(node, TestDatabaseState.Open);
    }

    [Fact]
    public async Task Only_owners_and_managers_open_it_and_it_is_shared_together_with_the_real_one()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await LiveAsync(service);
        var tablet = await node.AddTabletAsync();
        Assert.Equal("permission.missing", (await tablet.RefusalAsync(new OpenTestDatabase(true))).Code);
        using var practice = await OpenAsync(node);
        Assert.Equal("sharing.fixed", (await practice.RefusalAsync(new ShareOverNetwork(true))).Code);
    }

    internal static async Task<TestNode> LiveAsync(PunjabSimulator service, TimeSpan notice = default, TimeSpan? look = null)
    {
        var node = await LiveSite.OpenAsync(service);
        node.Change = options => options with { TestPort = _ => 0, SandboxTimes = options.SandboxTimes with { Notice = notice, Look = look ?? options.SandboxTimes.Look } };
        await node.RestartAsync();
        await LiveSite.SellAsync(node);
        await LiveSite.CloseAsync(node);
        await LiveSite.GoLiveAsync(node);
        await node.Counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
        return node;
    }

    /// <summary>The port after the real one may belong to another test that runs at the same time.</summary>
    private static async Task UseFreePortAsync(TestNode node)
    {
        node.Change = options => options with { TestPort = _ => 0 };
        await node.RestartAsync();
    }

    internal static async Task<Screen> OpenAsync(TestNode node)
    {
        await node.Counter.SendAsync(new OpenTestDatabase(true));
        await WaitAsync(node, TestDatabaseState.Open);
        return await SignInAsync(node);
    }

    /// <summary>The same counter with the same PIN, at the other address.</summary>
    private static async Task<Screen> SignInAsync(TestNode node)
    {
        var info = await node.Counter.AskAsync(new ReadTestDatabase());
        var screen = new Screen(new Uri(info.Address!), node.Business, node.Site) { Device = node.Counter.Device, Key = node.Counter.Key };
        await screen.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
        return screen;
    }

    internal static async Task<TestDatabaseInfo> WaitAsync(TestNode node, TestDatabaseState state)
    {
        for (var i = 0; ; i++)
        {
            var info = await node.Counter.AskAsync(new ReadTestDatabase());
            if (info.State == state) return info;
            Assert.True(i < 500, $"It is {info.State} instead of {state}. {node.ReadLogs()}");
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }

    internal static Task<Engine.Contracts.Sales.CompletedSale> SellAsync(TestNode node, Screen screen) => screen.SendAsync(new Engine.Contracts.Sales.CompleteSale(new(
        Guid.NewGuid(), null, [new(Guid.NewGuid(), node.Tea.ItemId, null, null, "Tea", 1, 100, 0, "standard")], 0, [new(PaymentMethod.Cash, 116, null)])));
}
