using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using App.Desk.Connection;
using App.Desk.Control;
using App.Desk.Parts;
using App.Desk.Start;
using App.Site;
using App.Site.Tests.Secrets;
using Modules.Restaurant;

namespace App.Desk.Tests;

/// <summary>Whether the site runs inside the app, beside it or on another computer: the person in front of it sees the same.</summary>
public sealed class OwnSiteTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("own-site-");
    private readonly ComputerProtection _protection = new();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public async Task The_app_starts_the_site_inside_itself_and_ends_it_only_after_asking()
    {
        var port = FindFreePort();
        await using var site = new OwnSite(Options(port), new FakeService());
        await using var cashier = await StartAsync(site);
        await cashier.SeesAsync("Set up this computer: 1 of 4");
        Assert.True(site.IsInside);
        Assert.Contains(_folder.FullName, _protection.Closed);

        var isOver = false;
        await cashier.LeaveAsync(() => isOver = true);
        await cashier.LeaveAsync(() => isOver = true);
        await cashier.SeesAsync("Tablets, kitchen screens and printers stop working");
        Assert.False(isOver);
        await cashier.PressAsync(DeskKey.Escape);
        Assert.Null(await cashier.LookAsync(d => d.Dialog));
        await cashier.LeaveAsync(() => isOver = true);
        await cashier.PressAsync(DeskKey.Enter);
        Assert.True(isOver);

        // Afterwards, nothing holds on to the records or to the address.
        await site.DisposeAsync();
        await using var next = await SiteNode.StartAsync(Options(port), Cancel);
        Assert.Null(next.Damage);
    }

    [Fact]
    public async Task A_site_that_already_runs_on_this_computer_is_used_and_goes_on_without_the_app()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var site = new OwnSite(Options(node.Node.Address.Port), new FakeService());
        await using var cashier = await StartAsync(site);
        await cashier.SeesAsync("Name of this device");
        Assert.False(site.IsInside);
        Assert.Empty(_folder.GetFiles());
        var isOver = false;
        await cashier.LeaveAsync(() => isOver = true);
        Assert.True(isOver);
    }

    [Fact]
    public async Task The_app_waits_for_a_service_and_never_starts_a_second_site_beside_it()
    {
        var port = FindFreePort();
        await using var site = new OwnSite(Options(port), new FakeService { State = SiteState.Changing });
        await using var cashier = await StartAsync(site);
        await cashier.SeesAsync("No connection. Trying again");
        Assert.False(site.IsInside);
        Assert.Empty(_folder.GetFiles());
        await using var service = await SiteNode.StartAsync(Options(port), Cancel);
        await cashier.SeesAsync("Set up this computer: 1 of 4");
    }

    [Fact]
    public async Task The_app_says_why_it_cannot_start_and_tries_again()
    {
        var port = FindFreePort();
        using var stranger = new HttpListener { Prefixes = { $"http://127.0.0.1:{port}/" } };
        stranger.Start();
        var answering = AnswerAsync(stranger);
        await using var site = new OwnSite(Options(port), new FakeService());
        var faults = new ConcurrentQueue<Exception>();
        await using var cashier = await StartAsync(site, faults.Enqueue);
        await cashier.SeesAsync("== The program cannot start. ==");
        await cashier.SeesAsync("Another program already uses");
        Assert.IsType<IOException>(Assert.Single(faults));
        stranger.Close();
        await answering;
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Set up this computer: 1 of 4");
        Assert.True(site.IsInside);
    }

    [Fact]
    public async Task Records_that_belong_to_another_person_of_the_computer_are_not_opened()
    {
        if (OperatingSystem.IsWindows()) return;
        File.SetUnixFileMode(_folder.FullName, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        await using var site = new OwnSite(Options(FindFreePort()), new FakeService());
        var problem = await Assert.ThrowsAsync<IOException>(() => site.StartAsync(Cancel));
        Assert.Contains("belongs to another person", problem.Message);
        File.SetUnixFileMode(_folder.FullName, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    [Fact]
    public async Task A_folder_with_files_of_other_people_stays_open_for_them()
    {
        await File.WriteAllTextAsync(Path.Combine(_folder.FullName, "family.jpg"), string.Empty, Cancel);
        for (var start = 1; start <= 2; start++)
        {
            await using var site = new OwnSite(Options(FindFreePort()), new FakeService());
            await site.StartAsync(Cancel);
            Assert.Empty(_protection.Closed);
        }
    }

    [Fact]
    public async Task An_invented_restaurant_never_opens_the_real_one_that_runs_beside_it()
    {
        // The place is a file, so the start breaks off before anything is invented. The real site would have been taken without a word.
        var file = Path.Combine(_folder.FullName, "no-folder");
        await File.WriteAllTextAsync(file, string.Empty, Cancel);
        await using var site = new OwnSite(Options(FindFreePort()) with { IsDemonstration = true, DataFolder = file }, new FakeService { State = SiteState.Changing });
        await Assert.ThrowsAnyAsync<IOException>(() => site.StartAsync(Cancel));
    }

    [Fact]
    public async Task Damaged_records_show_what_support_has_to_type_for_this_program()
    {
        var port = FindFreePort();
        await using (await SiteNode.StartAsync(Options(port), Cancel))
        {
        }

        // On a busy computer, the first site can leave its log behind, and the database would repair itself from it.
        foreach (var log in new[] { "site.db-wal", "site.db-shm" }) File.Delete(Path.Combine(_folder.FullName, log));
        await File.WriteAllTextAsync(Path.Combine(_folder.FullName, "site.db"), "This is no database.", Cancel);
        await using var site = new OwnSite(Options(port) with { Program = "BusinessEngine", Cloud = new Uri("https://cloud.example") }, new FakeService());
        await using var cashier = await StartAsync(site);
        await cashier.SeesAsync("BusinessEngine --replace");
        Assert.True(site.IsInside);
    }

    [Theory]
    [InlineData("http://127.0.0.1:5080", "http://127.0.0.1:5080/")]
    [InlineData("http://0.0.0.0:5080", "http://127.0.0.1:5080/")]
    [InlineData("http://*:6000", "http://127.0.0.1:6000/")]
    [InlineData("http://192.168.1.10:5080", "http://192.168.1.10:5080/")]
    public async Task The_app_finds_a_site_that_listens_for_the_whole_network(string address, string expected)
    {
        await using var site = new OwnSite(new SiteNodeOptions(_folder.FullName) { Address = address }, new FakeService { State = SiteState.Changing });
        Assert.Equal(expected, site.Address.ToString());
    }

    [Fact]
    public void What_the_app_remembers_is_encrypted_and_worth_nothing_on_another_computer()
    {
        var store = new FileDeskStore(_folder.FullName, _protection);
        Assert.Null(store.Read("device"));
        store.Write("device", "{\"Key\":\"A1B2C3\"}");
        store.Write("drafts", "چکن کڑاہی");
        Assert.Equal(("{\"Key\":\"A1B2C3\"}", "چکن کڑاہی"), (store.Read("device"), new FileDeskStore(_folder.FullName, _protection).Read("drafts")));
        Assert.All(_folder.GetFiles(), f => Assert.DoesNotMatch("A1B2C3|چکن", File.ReadAllText(f.FullName)));
        Assert.Null(new FileDeskStore(_folder.FullName, new ComputerProtection()).Read("device"));
        Assert.Contains(_folder.FullName, _protection.Closed);
    }

    private static Task<Cashier> StartAsync(OwnSite site, Action<Exception>? failed = null) => Cashier.StartAsync(site.Address, change: options => options with
    {
        Prepare = site.StartAsync,
        HoldsSite = () => site.IsInside,
        Failed = failed ?? options.Failed,
    });

    /// <summary>Another program that knows nothing of ours.</summary>
    private static async Task AnswerAsync(HttpListener stranger)
    {
        try
        {
            while (true)
            {
                var call = await stranger.GetContextAsync();
                call.Response.StatusCode = 404;
                call.Response.Close();
            }
        }
        catch (Exception problem) when (problem is HttpListenerException or ObjectDisposedException)
        {
            // It was closed.
        }
    }

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private SiteNodeOptions Options(int port) => new(_folder.FullName) { Address = $"http://127.0.0.1:{port}", Modules = [new RestaurantModule()], Protection = _protection };
}
