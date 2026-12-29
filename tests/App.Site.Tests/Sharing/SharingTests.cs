using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using App.Screens;
using App.Site.Health;
using App.Site.Sharing;
using App.Site.Sharing.Encryption;
using Engine.Contracts.Devices;
using Engine.Contracts.Security;

namespace App.Site.Tests.Sharing;

/// <summary>The second address of every computer, "::1", stands for the network of the building.</summary>
public sealed class SharingTests
{
    private static readonly SharingInfo Off = new(false, true, null, null);

    [Fact]
    public async Task Other_devices_connect_only_while_a_manager_shares_the_program()
    {
        await using var node = await OpenAsync();
        Assert.Equal(Off, await node.Counter.AskAsync(new ReadSharing()));
        await RefusesConnectionsAsync(node);

        // Nobody needs a key before anything is shared.
        Assert.False(File.Exists(Path.Combine(node.Folder, "tablet-authority")));

        // It goes on without a new start, and the counter keeps its connection.
        await using var changes = await node.Counter.ListenAsync();
        Assert.True(await node.Counter.SendAsync(new ShareOverNetwork(true)));
        var address = await WaitForAddressAsync(node);
        Assert.Equal(NetworkUri(node), new Uri(address));
        using var tablet = await Screen.ConnectAsync(address, node.Business, node.Site);
        Assert.Equal("https", tablet.Http.BaseAddress!.Scheme);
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
        Assert.False(await AnswersAsync(tablet.Http.BaseAddress));
        Assert.Equal(Off, await node.Counter.AskAsync(new ReadSharing()));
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
        using (var taken = new TcpListener(IPAddress.IPv6Loopback, node.Node.Address.Port))
        {
            taken.Start();
            await node.Counter.SendAsync(new ShareOverNetwork(true));
            await WaitAsync(() => Task.FromResult(node.ReadLogs().Contains("Other devices cannot connect at", StringComparison.Ordinal)));
            Assert.Equal(new SharingInfo(true, true, null, null), await node.Counter.AskAsync(new ReadSharing()));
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
        Assert.Equal(new SharingInfo(true, true, null, null), await node.Counter.AskAsync(new ReadSharing()));
        networks = ["[::1]"];
        await WaitForAddressAsync(node);
        var first = await ReadCertificateAsync(node);
        networks = [];
        await WaitAsync(() => Task.FromResult(node.Node.AddressForOthers is null));

        // Tablets trusted it once, and that is enough.
        networks = ["[::1]"];
        await WaitForAddressAsync(node);
        Assert.Equal(first, await ReadCertificateAsync(node));
        networks = [];
        await WaitAsync(async () => (await node.Counter.AskAsync(new ReadSharing())).Address is null && !await AnswersAsync(NetworkUri(node)));
    }

    [Fact]
    public async Task An_address_for_everyone_that_was_chosen_at_the_start_cannot_be_changed_on_the_screen()
    {
        await using var node = await TestNode.OpenAsync();
        node.Change = options => options with { Address = "http://0.0.0.0:0", ReadNetworks = () => ["[::1]"] };
        await node.Node.DisposeAsync();
        await node.RestartOnNewAddressAsync();

        // Even so, nothing but the certificate is there without encryption. The rest only listens for this computer.
        Assert.Equal("127.0.0.1", node.Node.Address.Host);
        Assert.Equal(HttpStatusCode.NotFound, await FindStatusAsync(NetworkUri(node)));
        using var tablet = await Screen.ConnectAsync(node.Node.AddressForOthers!, node.Business, node.Site);
        Assert.Equal(DeviceState.Waiting, await tablet.SendAsync(new RequestDevice("Tablet", tablet.Key)));

        using var counter = new Screen(node.Node.Address, node.Business, node.Site) { Device = node.Counter.Device, Key = node.Counter.Key };
        await counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
        var info = await counter.AskAsync(new ReadSharing());
        Assert.Equal((true, false, $"http://[::1]:{node.Node.Address.Port}"), (info.IsOn, info.CanChange, info.Address));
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
    public void Only_networks_of_a_building_are_shared(string address, bool expected)
    {
        Assert.Equal(expected, NetworkAddress.IsInBuilding(IPAddress.Parse(address)));
        Assert.Equal(expected, SiteAuthority.Reaches(IPAddress.Parse(address)));
    }

    [Fact]
    public async Task Without_encryption_there_is_nothing_but_the_certificate()
    {
        await using var node = await OpenAsync();
        await node.Counter.SendAsync(new ShareOverNetwork(true));
        var open = new Uri(await WaitForAddressAsync(node));
        using var http = new HttpClient { BaseAddress = open };
        foreach (var path in ScreenPages.Files.Except(ScreenPages.OfferFiles).Select(f => $"/screens/{f}").Concat(["/screens/start.json", "/v1/health", "/v1/changes", "/v1/commands/SignIn", "/v1/queries/ReadSharing"]))
        {
            using var answer = await http.GetAsync(path, Cancel);
            using var sent = await http.PostAsJsonAsync(path, new { }, Cancel);
            Assert.Equal((path, HttpStatusCode.NotFound, HttpStatusCode.NotFound), (path, answer.StatusCode, sent.StatusCode));
        }

        // It is the same one that a manager sees.
        var authority = await ReadCertificateAsync(node);
        var offer = await http.GetFromJsonAsync<OfferInfo>("/screens/offer.json", Cancel);
        var info = await node.Counter.AskAsync(new ReadSharing());
        Assert.Equal(info.Fingerprint, offer!.Fingerprint);
        Assert.StartsWith(info.Fingerprint!.Replace(" ", string.Empty, StringComparison.Ordinal), Convert.ToHexString(SHA256.HashData(authority)), StringComparison.Ordinal);
        Assert.StartsWith("https://[::1]:", offer.Address, StringComparison.Ordinal);

        // A device that did not install it is warned, and one that trusts another shop too.
        using var stranger = new HttpClient { BaseAddress = new Uri(offer.Address) };
        await Assert.ThrowsAsync<HttpRequestException>(() => stranger.GetAsync("/v1/health", Cancel));
        using var other = SiteAuthority.Create(DateTimeOffset.UtcNow);
        using var confused = Screen.Trust(other.File, new Uri(offer.Address));
        await Assert.ThrowsAsync<HttpRequestException>(() => confused.GetAsync("/v1/health", Cancel));
    }

    [Fact]
    public async Task The_certificate_is_renewed_while_the_program_runs_and_tablets_notice_nothing()
    {
        // The client looks at the real clock, so the program begins in the past.
        var time = new ManualTime(DateTimeOffset.UtcNow.AddDays(-20));
        await using var node = await TestNode.StartAsync();
        node.Change = options => options with { Address = "http://0.0.0.0:0", ReadNetworks = () => ["[::1]"], Time = time };
        await node.Node.DisposeAsync();
        await node.RestartOnNewAddressAsync();
        var authority = await ReadCertificateAsync(node);
        using var tablet = await Screen.ConnectAsync(node.Node.AddressForOthers!, node.Business, node.Site);
        Assert.Equal(HttpStatusCode.OK, (await tablet.Http.GetAsync("/v1/health", Cancel)).StatusCode);
        var first = await ReadServerAsync(tablet.Http.BaseAddress!, authority);
        Assert.Equal(first.Thumbprint, (await ReadServerAsync(tablet.Http.BaseAddress!, authority)).Thumbprint);

        time.Now = DateTimeOffset.UtcNow;
        var second = await ReadServerAsync(tablet.Http.BaseAddress!, authority);
        Assert.NotEqual(first.Thumbprint, second.Thumbprint);
        Assert.True(second.NotAfter > DateTime.Now.AddDays(29));
        Assert.Equal(HttpStatusCode.OK, (await tablet.Http.GetAsync("/v1/health", Cancel)).StatusCode);

        // Somebody corrects a clock that ran ahead.
        time.Now = DateTimeOffset.UtcNow.AddDays(-20);
        Assert.True((await ReadServerAsync(tablet.Http.BaseAddress!, authority)).NotBefore < time.Now.LocalDateTime);
    }

    [Theory]
    [InlineData(5080, 5443)]
    [InlineData(65172, 65535)]
    [InlineData(65173, 64810)]
    public void The_encrypted_address_has_a_port_of_its_own(int open, int encrypted) =>
        Assert.Equal(($"http://10.0.0.4:{open}", $"https://10.0.0.4:{encrypted}"), (new SharedAddress("10.0.0.4", open).Open, new SharedAddress("10.0.0.4", open).Encrypted));

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>What a tablet installs.</summary>
    private static async Task<byte[]> ReadCertificateAsync(TestNode node)
    {
        using var http = new HttpClient();
        return await http.GetByteArrayAsync(new Uri(new Uri(node.Node.AddressForOthers!), ScreenPages.CertificateAddress), Cancel);
    }

    /// <summary>What the main computer shows to a new connection. It has to be trusted.</summary>
    private static async Task<X509Certificate2> ReadServerAsync(Uri address, byte[] authority)
    {
        using var trusted = X509CertificateLoader.LoadCertificate(authority);
        using var line = new TcpClient(AddressFamily.InterNetworkV6);
        await line.ConnectAsync(IPAddress.IPv6Loopback, address.Port, Cancel);
        await using var stream = new SslStream(line.GetStream());
        var policy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust, CustomTrustStore = { trusted }, RevocationMode = X509RevocationMode.NoCheck };
        await stream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = "::1", CertificateChainPolicy = policy }, Cancel);
        return X509CertificateLoader.LoadCertificate(stream.RemoteCertificate!.GetRawCertData());
    }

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

    private static async Task<bool> AnswersAsync(Uri address) => await FindStatusAsync(address) is not null;

    /// <summary>What it answers without encryption, or null if nothing listens there.</summary>
    private static async Task<HttpStatusCode?> FindStatusAsync(Uri address)
    {
        try
        {
            using var line = new TcpClient(AddressFamily.InterNetworkV6);
            await line.ConnectAsync(IPAddress.IPv6Loopback, address.Port, Cancel);
            if (address.Scheme != Uri.UriSchemeHttp) return HttpStatusCode.OK;
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            using var answer = await http.GetAsync(new Uri(address, "/v1/health"), Cancel);
            return answer.StatusCode;
        }
        catch (Exception problem) when (problem is SocketException or HttpRequestException)
        {
            return null;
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
