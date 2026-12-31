using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using App.Cloud.Online;
using App.Cloud.Tests.Online;
using App.Cloud.Tests.Requests;
using App.Site;
using Engine.Contracts.Cash;
using Engine.Contracts.Commands;
using Engine.Contracts.Queries;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Contracts.Tax;
using Engine.Core.Taxes;
using Engine.Runtime.Items;
using Engine.Runtime.Settings;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sales;
using Modules.Kiosk;
using Modules.Restaurant;

namespace App.Cloud.Recovery.Tests.Registration;

/// <summary>An owner registers online, and connects the computer of the branch with a code. A real site and a real online service.</summary>
public sealed class RegistrationTests(PostgresServer server) : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("registered-site-");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public async Task A_registered_business_connects_its_computer_and_its_real_sales_reach_the_owner()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await RegisterAsync(cloud);
        Assert.False((await owner.AskAsync("ReadConnection")).GetProperty("isConnected").GetBoolean());
        var code = await CreateCodeAsync(owner);
        Assert.Matches("^([A-Z2-7]{4}-){3}[A-Z2-7]{4}$", code);

        await using var site = await RunningSite.StartAsync(Options(cloud, "main"), _ => { }, Cancel);
        var registered = await ConnectAsync(site.Node, code.ToLowerInvariant().Replace("-", " ", StringComparison.Ordinal));
        Assert.Equal((owner.Business, owner.Site, owner.User), (Id(registered, "businessId"), Id(registered, "siteId"), Id(registered, "ownerId")));
        Assert.Equal("Karachi Darbar", registered.GetProperty("settings").GetProperty("businessName").GetString());

        // A lost answer: the same computer asks again. Another one gets nothing.
        await ConnectAsync(site.Node, code);
        await using (var other = await SiteNode.StartAsync(Options(cloud, "other"), Cancel)) Assert.Equal("connection.code-wrong", await RefusedAsync(other, code));

        // Nothing is sent while the branch is testing.
        var device = Guid.NewGuid();
        await SendAsync(new SetUpSite(CreateSettings(owner.User), TestSite.OwnerPin, "Main computer", new SecretText(new string('k', 40)), "1"));
        Assert.Equal("settings.exist", await RefusedAsync(site.Node, code));
        var (large, small) = (Sample.Item("L", "Large", 1_800), Sample.Item("S", "Small", 50));
        foreach (var item in new[] { large, small }) await SendAsync(new SaveItem(item));
        await SellAsync();
        await Task.Delay(TimeSpan.FromSeconds(1), Cancel);
        var info = await owner.AskAsync("ReadConnection");
        Assert.True(info.GetProperty("isConnected").GetBoolean());
        Assert.False(info.GetProperty("hasRecords").GetBoolean());
        Assert.Equal(JsonValueKind.Null, info.GetProperty("codeEndsAt").ValueKind);

        var today = (await AskAsync(new ReadOpenDay())).BusinessDate;
        await SendAsync(new ChangeTaxRates(today, [new("standard", "Cash", 16), new("standard", "Digital", 8)], IsConfirmed: true));
        var open = await AskAsync(new ReadOpenDay());
        await SendAsync(new CloseDay(open.BusinessDate, [.. open.Holders.Select(h => new CashCount(h.HolderId, 2_204))]));
        var before = site.Node;
        await SendAsync(new GoLive(new Dictionary<string, string> { ["1"] = "700001", ["2"] = "700002" }));
        await HandoverSite.UntilAsync(() => Task.FromResult(!ReferenceEquals(before, site.Node)), 10, "The site did not start again.");
        await SellAsync();
        await HandoverSite.UntilAsync(async () => await CountAsync("documents") == 1, 10, "The real sale did not reach the cloud.");
        await HandoverSite.UntilAsync(async () => await CountAsync("sync_sites WHERE is_complete = 1") == 1, 10, "The records are not complete.");
        Assert.Equal(0, await cloud.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM site_settings WHERE version = 0 AND settings_json LIKE '%\"mode\":\"Live\"%'"));

        // The owner is still signed in. The branch is real now, and only support can replace its computer.
        Assert.True((await owner.AskAsync("ReadConnection")).GetProperty("hasRecords").GetBoolean());
        Assert.Equal("connection.in-use", await owner.RefusalAsync("commands/CreateConnectionCode", new { }));

        Task SellAsync() => SendAsync(new CompleteSale(new SaleDraft(Guid.NewGuid(), null, [Till.Line(large, 1), Till.Line(small, 4)], 100, [Till.Pay(PaymentMethod.Cash, 2_204)])));
        async Task<int> CountAsync(string what) => await cloud.Pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM (SELECT * FROM {what}) t WHERE t.business_id = '{owner.Business}'");
        Task<TResult> SendAsync<TResult>(ICommand<TResult> command) =>
            site.Node.Engine.ExecuteAsync(command, new CommandContext(Guid.NewGuid(), owner.Business, owner.Site, device, owner.User, cloud.Time.Now), Cancel);
        Task<TResult> AskAsync<TResult>(IQuery<TResult> query) => site.Node.Queries.AskAsync(query, new QueryContext(owner.Business, owner.Site, device, owner.User), Cancel);
    }

    [Fact]
    public async Task A_code_ends_after_seven_days_and_a_new_one_takes_the_place_of_the_old_one()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await RegisterAsync(cloud);
        await using var site = await SiteNode.StartAsync(Options(cloud, "main"), Cancel);
        var (first, second) = (await CreateCodeAsync(owner), await CreateCodeAsync(owner));
        Assert.Equal("connection.code-wrong", await RefusedAsync(site, first));
        cloud.Time.Now += TimeSpan.FromDays(7);
        Assert.Equal("connection.code-wrong", await RefusedAsync(site, second));

        // Signing in again, because a week is long.
        Assert.True(await owner.SignInAsync(Name));
        var third = await CreateCodeAsync(owner);
        cloud.Time.Now += TimeSpan.FromDays(7) - TimeSpan.FromMinutes(1);
        await ConnectAsync(site, third);

        // Windows was installed again while the branch was testing. The new computer takes the place of the old one.
        Assert.True(await owner.SignInAsync(Name));
        await using var again = await SiteNode.StartAsync(Options(cloud, "again"), Cancel);
        await ConnectAsync(again, await CreateCodeAsync(owner));
        Assert.Equal(1, await cloud.Pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM sync_sites WHERE business_id = '{owner.Business}'"));
    }

    [Fact]
    public async Task Only_one_of_two_computers_that_use_a_code_at_the_same_moment_becomes_the_branch()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await RegisterAsync(cloud);
        await using var first = await SiteNode.StartAsync(Options(cloud, "first"), Cancel);
        await using var second = await SiteNode.StartAsync(Options(cloud, "second"), Cancel);
        var code = await CreateCodeAsync(owner);

        var answers = await Task.WhenAll(TypeAsync(first, code), TypeAsync(second, code));

        Assert.Single(answers, a => a.Item1 == HttpStatusCode.OK);
        var refused = Assert.Single(answers, a => a.Item1 == HttpStatusCode.Conflict);
        Assert.Equal("connection.code-wrong", refused.Item2.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Two_kinds_of_business_live_beside_each_other_and_a_code_works_only_in_the_right_program()
    {
        await using var cloud = await OnlineCloud.StartWithTwoKindsAsync(server);
        using var stranger = cloud.Open();
        Assert.Equal("request.invalid", await stranger.RefusalAsync("commands/Register", Form));
        Assert.Equal("request.invalid", await stranger.RefusalAsync("commands/Register", new Dictionary<string, string>(Form) { ["kind"] = "selfordering" }));
        using var diner = await RegisterAsync(cloud, "restaurant");
        using var kiosk = await RegisterAsync(cloud, "kiosk", "bilal@example.com");
        var (forDiner, forKiosk) = (await CreateCodeAsync(diner), await CreateCodeAsync(kiosk));
        await using var right = await SiteNode.StartAsync(Options(cloud, "right"), Cancel);
        await using var other = await SiteNode.StartAsync(Options(cloud, "other") with { Modules = [new KioskModule()] }, Cancel);

        // The wrong program does not use the code up.
        Assert.Equal("connection.other-program", await RefusedAsync(right, forKiosk));
        Assert.Equal("connection.other-program", await RefusedAsync(other, forDiner));
        Assert.Equal("restaurant", ModuleOf(await ConnectAsync(right, forDiner)));
        Assert.Equal("kiosk", ModuleOf(await ConnectAsync(other, forKiosk)));

        static string? ModuleOf(JsonElement connected) => Assert.Single(connected.GetProperty("settings").GetProperty("modules").EnumerateArray()).GetString();
    }

    [Fact]
    public void No_more_businesses_than_expected_can_be_registered_in_one_day()
    {
        var time = new ManualTime(DateTimeOffset.UnixEpoch);
        var limit = new RegistrationLimit(time);
        for (var i = 0; i < RegistrationLimit.MostInDay; i++) limit.Count();
        Assert.Equal("registration.paused", Assert.Throws<CommandRefusedException>(limit.Count).Code);
        time.Now += TimeSpan.FromDays(1);
        limit.Count();
    }

    [Fact]
    public async Task Guessed_codes_and_repeated_registrations_are_slowed_down()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var http = new HttpClient { BaseAddress = cloud.Node.Address };
        for (var i = 0; i < ComputerDoor.MostInHour; i++) Assert.Equal((HttpStatusCode.Conflict, "connection.code-wrong"), await GuessAsync());
        Assert.Equal((HttpStatusCode.TooManyRequests, "request.too-often"), await GuessAsync());

        using var stranger = cloud.Open();
        for (var i = 0; i < OnlineDoors.RegistrationsInHour; i++) await stranger.DoAsync("Register", Form);
        Assert.Equal("request.too-often", await stranger.RefusalAsync("commands/Register", Form));

        async Task<(HttpStatusCode, string?)> GuessAsync()
        {
            using var answer = await http.PostAsJsonAsync("/v1/sync/connection", new { code = $"AAAA-AAAA-AAAA-{Guid.NewGuid().ToString("N")[..4]}", key = new string('k', 64), modules = new[] { "restaurant" } }, Cancel);
            return (answer.StatusCode, (await answer.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("code").GetString());
        }
    }

    [Theory]
    [InlineData("businessName", "", "settings.name-invalid")]
    [InlineData("ownerName", "A name that is much longer than any name that fits on a receipt of 80 mm", "settings.name-invalid")]
    [InlineData("siteCode", "GUL-2", "settings.code-invalid")]
    [InlineData("area", "XYZ", "request.invalid")]
    [InlineData("language", "de", "request.invalid")]
    public async Task A_registration_with_a_wrong_entry_is_refused_and_keeps_nothing(string field, string value, string refusal)
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var stranger = cloud.Open();
        var before = await cloud.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM site_settings");
        Assert.Equal(refusal, await stranger.RefusalAsync("commands/Register", new Dictionary<string, string>(Form) { [field] = value }));
        Assert.Equal(before, await cloud.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM site_settings"));
    }

    [Fact]
    public async Task A_code_without_an_online_service_or_without_internet_says_so()
    {
        await using var alone = await SiteNode.StartAsync(new SiteNodeOptions(Path.Combine(_folder.FullName, "alone")) { Address = "http://127.0.0.1:0" }, Cancel);
        Assert.Equal("connection.not-offered", await RefusedAsync(alone, "AAAA-AAAA-AAAA-AAAA"));
        await using var lost = await SiteNode.StartAsync(
            new SiteNodeOptions(Path.Combine(_folder.FullName, "lost")) { Address = "http://127.0.0.1:0", Cloud = new Uri("http://127.0.0.1:9") }, Cancel);
        Assert.Equal("connection.no-internet", await RefusedAsync(lost, "AAAA-AAAA-AAAA-AAAA"));
    }

    private const string Name = "nadia@example.com";

    private static readonly Dictionary<string, string> Form = new()
    {
        ["businessName"] = "Karachi Darbar",
        ["siteName"] = "Gulberg",
        ["siteCode"] = "gul2",
        ["address"] = "Main Boulevard",
        ["area"] = "PRA",
        ["ownerName"] = "Nadia",
        ["language"] = "en",
    };

    private static async Task<OnlineBrowser> RegisterAsync(OnlineCloud cloud, string? kind = null, string name = Name)
    {
        var owner = cloud.Open();
        var form = kind is null ? Form : new Dictionary<string, string>(Form) { ["kind"] = kind };
        var info = await owner.JoinAsync((await owner.DoAsync("Register", form)).GetProperty("link").GetString()!, name);
        Assert.Equal(("Karachi Darbar", "Nadia"), (info.GetProperty("businessName").GetString(), info.GetProperty("name").GetString()));
        return owner;
    }

    private static async Task<string> CreateCodeAsync(OnlineBrowser owner) => (await owner.DoAsync("CreateConnectionCode", new { })).GetProperty("code").GetString()!;

    private static async Task<JsonElement> ConnectAsync(SiteNode site, string code)
    {
        var (status, answer) = await TypeAsync(site, code);
        Assert.True(status == HttpStatusCode.OK, $"{answer}");
        return answer;
    }

    private static async Task<string?> RefusedAsync(SiteNode site, string code)
    {
        var (status, answer) = await TypeAsync(site, code);
        Assert.Equal(HttpStatusCode.Conflict, status);
        return answer.GetProperty("code").GetString();
    }

    private static async Task<(HttpStatusCode, JsonElement)> TypeAsync(SiteNode site, string code)
    {
        using var http = new HttpClient { BaseAddress = site.Address };
        using var answer = await http.PostAsJsonAsync("/screens/connection", new { code }, Cancel);
        return (answer.StatusCode, await answer.Content.ReadFromJsonAsync<JsonElement>(Cancel));
    }

    private static Guid Id(JsonElement answer, string name) => answer.GetProperty(name).GetGuid();

    private static SiteSettings CreateSettings(Guid owner) => Sample.Settings(Enum.GetValues<StaffRole>().ToDictionary(r => r, _ => owner)) with
    {
        BusinessName = "Karachi Darbar",
        SiteName = "Gulberg",
        SiteCode = "GUL2",
        Mode = OperatingMode.Test,
        Modules = ["restaurant"],
        Submission = Sample.Submission,
        Staff = [new StaffMember(owner, "Nadia", StaffRole.Owner)],
    };

    private SiteNodeOptions Options(OnlineCloud cloud, string folder) => new(Path.Combine(_folder.FullName, folder))
    {
        Address = "http://127.0.0.1:0",
        Cloud = cloud.Node.Address,
        Time = cloud.Time,
        PinRounds = 10,
        Modules = [new RestaurantModule()],
        Connectors = TestSite.Connectors,
    };
}
