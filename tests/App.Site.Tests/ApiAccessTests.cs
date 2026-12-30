using System.Net;
using App.Shipped;
using App.Web.Identity;
using App.Web.Operations;
using Engine.Contracts.Devices;
using Engine.Contracts.Items;
using Engine.Contracts.Security;
using Engine.Runtime.Settings;
using Microsoft.AspNetCore.Http;

namespace App.Site.Tests;

public sealed class ApiAccessTests
{
    [Fact]
    public async Task Not_even_an_owner_can_send_settings_as_if_they_came_from_the_cloud()
    {
        await using var node = await TestNode.OpenAsync();
        using var answer = await node.Counter.PostAsync(new ReceiveSettings(new SettingsDownload(1, true, [])));
        Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode);
    }

    [Fact]
    public async Task Everything_except_starting_out_needs_a_person_who_is_signed_in()
    {
        await using var node = await TestNode.OpenAsync([.. ShippedModules.All]);
        var operations = SiteNode.DescribeOperations();
        Assert.Contains(operations, o => o.Path == "/v1/commands/restaurant.SaveDish");
        Assert.Equal(
            ["RequestDevice Nothing", "SetUpSite ThisComputer", "SignIn Device"],
            operations.Where(o => o.Proof != ProofNeeded.Person).Select(o => $"{o.Name} {o.Proof}").Order());

        node.Counter.Code = new string('A', 64);
        foreach (var operation in operations.Where(o => o.Proof == ProofNeeded.Person))
        {
            using var answer = await node.Counter.SendAsync(HttpMethod.Post, operation.Path);
            Assert.Equal((HttpStatusCode.Unauthorized, "staff.signed-out"), await Screen.RefusalAsync(answer));
        }
    }

    [Fact]
    public async Task A_device_with_a_wrong_key_is_not_recognised_and_a_new_or_blocked_one_is_refused()
    {
        await using var node = await TestNode.OpenAsync();
        var tablet = await node.AddTabletAsync();
        Assert.Single(await tablet.AskAsync(new FindItems("tea")));

        var thief = new Screen(node.Node.Address, node.Business, node.Site) { Device = tablet.Device, User = tablet.User, Code = tablet.Code };
        Assert.Equal((HttpStatusCode.Unauthorized, "device.not-recognised"), await thief.RefusalAsync(new FindItems("tea")));
        Assert.Equal("device.not-recognised", (await thief.RefusalAsync(new SignIn(TestNode.OperatorPin))).Code);

        var unknown = node.AddScreen();
        await unknown.SendAsync(new RequestDevice("New", unknown.Key));
        unknown.User = tablet.User;
        Assert.Equal("device.not-approved", (await unknown.RefusalAsync(new SignIn(TestNode.OperatorPin))).Code);

        await node.Counter.SendAsync(new BlockDevice(tablet.Device, "Lost"));
        Assert.Equal((HttpStatusCode.Unauthorized, "device.blocked"), await tablet.RefusalAsync(new FindItems("tea")));
    }

    [Fact]
    public async Task The_person_is_the_one_who_signed_in_whatever_the_request_claims()
    {
        await using var node = await TestNode.OpenAsync();
        var tablet = await node.AddTabletAsync();
        tablet.User = node.Staff[StaffRole.Owner];
        Assert.Equal((HttpStatusCode.Forbidden, "permission.missing"), await tablet.RefusalAsync(new ListDevices()));

        // The code of one device is worth nothing on another.
        (node.Counter.Code, tablet.Code) = (tablet.Code, node.Counter.Code);
        Assert.Equal("staff.signed-out", (await tablet.RefusalAsync(new ListDevices())).Code);
        Assert.Equal("staff.signed-out", (await node.Counter.RefusalAsync(new ListDevices())).Code);
    }

    [Fact]
    public async Task The_code_is_given_once_and_not_again_for_a_repeated_command()
    {
        await using var node = await TestNode.OpenAsync();
        var id = Guid.NewGuid();
        Assert.Equal(64, (await node.Counter.SendAsync(new SignIn(TestNode.OwnerPin), id)).Code!.Reveal().Length);
        var repeated = await node.Counter.SendAsync(new SignIn(TestNode.OwnerPin), id);
        Assert.Equal((SignInStatus.SignedIn, null), (repeated.Status, repeated.Code));
    }

    [Theory]
    [InlineData("127.0.0.1", "127.0.0.1", true)]
    [InlineData("::1", "localhost", true)]
    [InlineData("::ffff:127.0.0.1", "[::1]", true)]
    [InlineData("192.168.1.20", "127.0.0.1", false)]
    [InlineData("127.0.0.1", "prices.example.com", false)]
    [InlineData(null, "localhost", false)]
    public void Only_a_request_from_the_same_computer_may_set_up_the_site(string? sender, string host, bool expected)
    {
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = sender is null ? null : IPAddress.Parse(sender);
        http.Request.Host = new HostString(host);
        Assert.Equal(expected, Identifier.IsThisComputer(http));
    }

    [Fact]
    public async Task A_page_from_the_internet_cannot_set_up_the_site()
    {
        await using var node = await TestNode.StartAsync();
        var browser = node.AddScreen();
        browser.User = node.Staff[StaffRole.Owner];
        browser.Http.DefaultRequestHeaders.Host = "prices.example.com";
        Assert.Equal((HttpStatusCode.Forbidden, "site.other-computer"), await browser.RefusalAsync(node.SetUp()));
        browser.Http.DefaultRequestHeaders.Host = null;
        Assert.Equal(1, await browser.SendAsync(node.SetUp()));
        Assert.Equal("settings.exist", (await browser.RefusalAsync(node.SetUp())).Code);
    }

    [Fact]
    public async Task A_second_business_cannot_take_the_place_of_the_first_one()
    {
        await using var node = await TestNode.OpenAsync();
        using var other = new Screen(node.Node.Address, Guid.NewGuid(), Guid.NewGuid()) { User = node.Staff[StaffRole.Owner] };
        Assert.Equal((HttpStatusCode.Conflict, "settings.exist"), await other.RefusalAsync(node.SetUp()));
        Assert.Contains($"{node.Site}", await node.Counter.Http.GetStringAsync("/screens/start.json", TestContext.Current.CancellationToken), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Strangers_can_only_ask_a_few_times_a_minute_and_known_devices_go_on()
    {
        await using var node = await TestNode.OpenAsync();
        var codes = new List<string>();
        for (var i = 0; i < 12; i++)
        {
            var stranger = node.AddScreen();
            using var answer = await stranger.PostAsync(new RequestDevice("Stranger", stranger.Key));
            codes.Add(answer.IsSuccessStatusCode ? "accepted" : (await Screen.RefusalAsync(answer)).Code);
        }

        Assert.Equal([.. Enumerable.Repeat("accepted", 10), "request.too-many", "request.too-many"], codes);
        Assert.Equal(11, (await node.Counter.AskAsync(new ListDevices())).Count);
    }
}
