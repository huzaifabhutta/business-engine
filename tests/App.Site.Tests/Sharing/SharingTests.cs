using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using App.Site.Health;
using App.Site.Sharing;
using Engine.Contracts.Devices;
using Engine.Contracts.Security;

namespace App.Site.Tests;

/// <summary>The second address of every computer, "::1", stands for the network of the building.</summary>
public sealed class SharingTests
{
    [Fact]
    public async Task Other_devices_connect_only_while_a_manager_shares_the_program()
    {
        await using var node = await OpenAsync();
        Assert.Equal(new SharingInfo(false, true, null), await node.Counter.AskAsync(new ReadSharing()));
        await RefusesConnectionsAsync(node);

        // It goes on without a new start, and the counter keeps its connection.
        await using var changes = await node.Counter.ListenAsync();
        Assert.True(await node.Counter.SendAsync(new ShareOverNetwork(true)));
        var address = await WaitForAddressAsync(node);
        Assert.Equal(NetworkUri(node), new Uri(address));
        using var tablet = new Screen(new Uri(address), node.Business, node.Site);
        Assert.Equal(address, (await tablet.Http.GetFromJsonAsync<JsonElement>("/screens/start.json", TestContext.Current.CancellationToken)).GetProperty("networkAddress").GetString());
        Assert.Equal(DeviceState.Waiting, await tablet.SendAsync(new RequestDevice("Tablet", tablet.Key)));
        await node.Counter.SendAsync(new ApproveDevice(tablet.Device, null));
        await tablet.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
        await using var watching = await tablet.ListenAsync();

        // A tablet that listens all the time does not hold it up.
        var clock = Stopwatch.StartNew();
        await node.Counter.SendAsync(new ShareOverNetwork(false));
        await WaitAsync(async () => !await AnswersAsync(NetworkUri(node)));
        Assert.Equal("start", (await watching.NextAsync())!.Value.Kind);
        Assert.Null(await watching.NextAsync());
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(2), $"It took {clock.Elapsed}.");
        Assert.Equal(new SharingInfo(false, true, null), await node.Counter.AskAsync(new ReadSharing()));
        Assert.Equal("2", await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM audit_entries WHERE action = 'network.shared'"));
    }

    [Fact]
    public async Task Only_a_manager_shares_it_and_reads_about_the_computer()
    {
        await using var node = await OpenAsync();
        var tablet = await node.AddTabletAsync();
        Assert.Equal((HttpStatusCode.Forbidden, "permission.missing"), await tablet.RefusalAsync(new ShareOverNetwork(true)));
        Assert.Equal((HttpStatusCode.Forbidden, "permission.missing"), await tablet.RefusalAsync(new ReadComputer()));
        Assert.Equal(new ComputerInfo(ProgramVersion.Current, null), await node.Counter.AskAsync(new ReadComputer()));
        Assert.False((await tablet.AskAsync(new ReadSharing())).IsOn);
        await RefusesConnectionsAsync(node);
    }

    [Fact]
    public async Task The_choice_stays_after_a_new_start()
    {
        await using var node = await OpenAsync();
        await node.Counter.SendAsync(new ShareOverNetwork(true));
        await WaitForAddressAsync(node);
        var shared = NetworkUri(node);
        await node.RestartAsync(async () => Assert.False(await AnswersAsync(shared)));
        await WaitForAddressAsync(node);
        Assert.True(await AnswersAsync(NetworkUri(node)));
        await node.Counter.SendAsync(new ShareOverNetwork(false));
        await node.RestartAsync();
        Assert.False((await node.Counter.AskAsync(new ReadSharing())).IsOn);
        await RefusesConnectionsAsync(node);
    }

    [Fact]
    public async Task The_counter_works_when_the_address_is_taken_and_others_connect_once_it_is_free()
    {
        await using var node = await OpenAsync(() => ["[::1]"]);
        using (var taken = new System.Net.Sockets.TcpListener(IPAddress.IPv6Loopback, node.Node.Address.Port))
        {
            taken.Start();
            await node.Counter.SendAsync(new ShareOverNetwork(true));
            await WaitAsync(() => Task.FromResult(node.ReadLogs().Contains("Other devices cannot connect at", StringComparison.Ordinal)));
            Assert.Equal(new SharingInfo(true, true, null), await node.Counter.AskAsync(new ReadSharing()));
        }

        await WaitForAddressAsync(node);
        Assert.True(await AnswersAsync(NetworkUri(node)));
    }

    [Fact]
    public async Task It_follows_the_network_when_the_router_gives_another_address()
    {
        IReadOnlyList<string> networks = [];
        await using var node = await OpenAsync(() => networks);
        await node.Counter.SendAsync(new ShareOverNetwork(true));
        Assert.Equal(new SharingInfo(true, true, null), await node.Counter.AskAsync(new ReadSharing()));
        networks = ["[::1]"];
        await WaitForAddressAsync(node);
        networks = [];
        await WaitAsync(async () => (await node.Counter.AskAsync(new ReadSharing())).Address is null && !await AnswersAsync(NetworkUri(node)));
    }

    [Fact]
    public async Task An_address_for_everyone_that_was_chosen_at_the_start_cannot_be_changed_on_the_screen()
    {
        await using var node = await TestNode.OpenAsync();
        node.Change = options => options with { Address = "http://0.0.0.0:0", ReadNetworks = () => ["192.168.1.5"] };
        await node.Node.DisposeAsync();
        await node.RestartOnNewAddressAsync();
        using var counter = new Screen(new Uri($"http://127.0.0.1:{node.Node.Address.Port}"), node.Business, node.Site) { Device = node.Counter.Device, Key = node.Counter.Key };
        await counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
        Assert.Equal(new SharingInfo(true, false, $"http://192.168.1.5:{node.Node.Address.Port}"), await counter.AskAsync(new ReadSharing()));
        Assert.Equal("sharing.fixed", (await counter.RefusalAsync(new ShareOverNetwork(false))).Code);
    }

    [Theory]
    [InlineData("192.168.1.20", true)]
    [InlineData("10.0.0.4", true)]
    [InlineData("172.16.0.9", true)]
    [InlineData("172.32.0.9", false)]
    [InlineData("169.254.10.1", false)]
    [InlineData("39.40.1.2", false)]
    [InlineData("fe80::1", false)]
    public void Only_networks_of_a_building_are_shared(string address, bool expected) => Assert.Equal(expected, NetworkAddress.IsInBuilding(IPAddress.Parse(address)));

    /// <param name="networks">If it is given, the program looks at it all the time. Otherwise it has to notice the choice by itself.</param>
    private static async Task<TestNode> OpenAsync(Func<IReadOnlyList<string>>? networks = null)
    {
        var node = await TestNode.OpenAsync();
        node.Change = options => options with { ReadNetworks = networks ?? (() => ["[::1]"]), SharingPause = networks is null ? options.SharingPause : TimeSpan.FromMilliseconds(50) };
        await node.RestartAsync();
        return node;
    }

    private static Uri NetworkUri(TestNode node) => new($"http://[::1]:{node.Node.Address.Port}");

    private static async Task RefusesConnectionsAsync(TestNode node) => Assert.False(await AnswersAsync(NetworkUri(node)));

    private static async Task<bool> AnswersAsync(Uri address)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        try
        {
            using var answer = await http.GetAsync(new Uri(address, "/v1/health"), TestContext.Current.CancellationToken);
            return answer.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    private static async Task<string> WaitForAddressAsync(TestNode node)
    {
        await WaitAsync(() => Task.FromResult(node.Node.AddressForOthers is not null));
        return node.Node.AddressForOthers!;
    }

    private static async Task WaitAsync(Func<Task<bool>> isTrue)
    {
        var clock = Stopwatch.StartNew();
        while (!await isTrue())
        {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(8), "It never happens.");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }
}
