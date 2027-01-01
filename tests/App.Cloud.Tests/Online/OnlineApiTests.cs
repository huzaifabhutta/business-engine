using System.Net.Http.Json;
using System.Text.Json;
using App.Cloud.Online;
using App.Screens;
using App.Screens.Tests;
using App.Site;
using App.Web.Description;
using App.Web.Json;
using Architecture.Tests;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Runtime.Settings;
using Engine.Storage.Tests;
using Microsoft.AspNetCore.Routing;

namespace App.Cloud.Tests.Online;

public sealed class OnlineApiTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Over_the_internet_there_are_only_settings_and_signing_in_but_no_selling()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        Assert.Equal(
            [
                "AllowSupport", "AnswerOwnerQuestion", "ApplySettings", "BringSettlementBack", "ChangePermissions", "ChangePicture", "ChangeTaxRates", "CopyReceipt", "DescribeItem", "EndSupport", "EnterSettlement", "ImportSettlements", "InviteOwner", "Join", "MatchSettlement", "RemoveStaffMember", "restaurant.ArrangeArea", "restaurant.ImportMenu", "restaurant.SaveArea", "restaurant.SaveCosts", "restaurant.SaveDish", "restaurant.SaveExtra",
                "restaurant.SaveMenuGroup", "restaurant.SavePlace", "restaurant.SaveTable", "SaveItem", "SavePageLayout", "SaveReceiptDesign", "SaveSettlementTerms", "SaveSiteProfile", "SaveStaffMember", "selfordering.ChooseAcceptance", "selfordering.ReplaceCode", "selfordering.SaveSpot", "SetSettlementAside", "SignInWithPassword", "SignOut", "SwitchModule", "SwitchPart", "UndoSettlementMatch", "VisitAsSupport",
            ],
            cloud.Node.Operations.Where(o => o.IsCommand).Select(o => o.Name).Order(StringComparer.OrdinalIgnoreCase));

        using var owner = await cloud.JoinAsync();
        foreach (var command in new[] { "CompleteSale", "ApproveDiscount", "ReturnGoods", "MoveCash", "OpenDrawer", "RecordJobState", "CloseDay", "ReceiveSettings", "ContinueSite", "RenewAccess", "RecoverRecords", "StartTaxRequest", "RecordTaxResult", "SetUpSite", "InviteFirstOwner", "RegisterBusiness", "Register", "CreateConnectionCode", "AddSite", "GiveConnectionCode", "ConnectComputer", "SetPin", "ApproveDevice" })
        {
            using var answer = await owner.PostAsync($"/v1/commands/{command}", new { });
            Assert.Equal(System.Net.HttpStatusCode.NotFound, answer.StatusCode);
        }
    }

    [Fact]
    public async Task The_file_of_the_online_api_matches_the_program_and_has_all_that_a_site_does_not_offer()
    {
        const string File = "docs/api/online.json";
        var described = OnlineApi.DescribeOperations();
        var expected = ApiDescription.Create(described).ToJsonString(new(ApiJson.Options) { WriteIndented = true }) + "\n";
        Assert.True(Repository.Read(File) == expected, $"{File} is old. If the change does not break older pages, write it again: App.Cloud --write-api-file {File}");

        await using var cloud = await OnlineCloud.StartAsync(server);
        var atTheSite = SiteNode.DescribeOperations().Select(o => o.Path).ToHashSet();
        Assert.Equal(cloud.Node.Operations.Select(o => o.Path).Where(p => !atTheSite.Contains(p)), described.Select(o => o.Path).Where(p => !atTheSite.Contains(p)));
    }

    [Fact]
    public async Task Every_address_fails_with_the_id_of_another_business()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        var other = Guid.NewGuid();
        var otherSite = await cloud.AddSiteAsync(other, "Other");

        (owner.Business, owner.Site) = (other, otherSite);
        foreach (var (path, code) in await AskEverythingAsync(cloud, owner)) Assert.True(code == "staff.signed-out", $"{path} answered {code}.");
    }

    /// <summary>One business can have different owners for its sites. The same person may only be a manager there, or not work there at all.</summary>
    [Theory]
    [InlineData(StaffRole.Manager, "online.owners-only")]
    [InlineData(null, "staff.unknown")]
    public async Task Every_address_fails_at_a_site_that_belongs_to_another_owner(StaffRole? role, string expected)
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        var second = await cloud.AddSiteAsync(owner.Business, "Second");
        await cloud.GiveAwayAsync(second, owner.User, role);
        owner.Site = second;
        foreach (var (path, code) in await AskEverythingAsync(cloud, owner))
        {
            // The rest of a long answer belongs to whoever asked for its beginning.
            var other = path == "/v1/site" ? "online.owners-only" : path.StartsWith("/v1/pages/", StringComparison.Ordinal) ? "page.expired" : expected;
            Assert.True(code == other, $"{path} answered {code}.");
        }
    }

    /// <summary>What each address answers for a person. The ones for the programs of sites and for guests do not take the code of a person at all, so they are left out.</summary>
    private static async Task<IReadOnlyList<(string Path, string? Code)>> AskEverythingAsync(OnlineCloud cloud, OnlineBrowser owner)
    {
        // These say nothing about any business, or ask for the password, the link or the key of a picture itself.
        string[] open = ["/v1/health", "/v1/openapi.json", "/v1/queries/ReadInvitation", "/v1/commands/Join", "/v1/commands/SignInWithPassword", "/v1/commands/VisitAsSupport", "/v1/pictures/{key}"];

        // The pages are the same for everyone, and have nothing of a business in them.
        var pages = ScreenPages.Files.Where(f => !f.EndsWith("/index.html", StringComparison.Ordinal)).Select(f => $"/screens/{f}")
            .Concat(PageFiles.Restaurant.Files.Select(f => $"/screens/{PageFiles.Restaurant.Folder}{f}")).Concat(["/", "/screens/businesses.json", ScreenPages.OfficeAddress, ScreenPages.GuestAddress, ScreenPages.OldGuestAddress]).ToHashSet();
        var addresses = cloud.Node.Addresses.Where(a => !pages.Contains(a.RoutePattern.RawText!)).ToArray();
        Assert.Equal(pages.Count, cloud.Node.Addresses.Count - addresses.Length);

        // Besides the operations: health, description, site, pages, pictures, ten for the programs of sites, and six for guests.
        Assert.Equal(cloud.Node.Operations.Count + 21, addresses.Length);
        Assert.Subset(addresses.Select(a => a.RoutePattern.RawText!).ToHashSet(), open.ToHashSet());

        var answers = new List<(string, string?)>();
        foreach (var address in addresses.Where(a => !open.Contains(a.RoutePattern.RawText)))
        {
            var path = address.RoutePattern.RawText!.Replace("{next}", $"{new string('A', 32)}-200", StringComparison.Ordinal);
            var type = cloud.Node.Operations.FirstOrDefault(o => o.Path == path)?.InputType;
            using var answer = await owner.PostAsync(path, type is null ? new { } : AnyContent.Of(type), address.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods[0]);
            var code = (await answer.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("code").GetString();
            if (path.StartsWith("/v1/sync/", StringComparison.Ordinal) || path.StartsWith("/v1/guest/", StringComparison.Ordinal)) Assert.True(code == "request.invalid", $"{path} answered {code}.");
            else answers.Add((path, code));
        }

        return answers;
    }

    [Fact]
    public async Task The_key_of_a_site_does_not_open_another_business()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        var other = Guid.NewGuid();
        var otherSite = await cloud.AddSiteAsync(other, "Other");
        await CloudNode.AllowAsync(TestCloud.Options(cloud.Pair), other, otherSite, Cancel);

        // A computer that is not connected yet has no key. It is the only one that sends the code of an owner instead.
        foreach (var address in cloud.Node.Addresses.Where(
            a => a.RoutePattern.RawText!.StartsWith("/v1/sync/", StringComparison.Ordinal) && a.RoutePattern.RawText != Engine.Sync.SyncHeaders.ConnectionPath))
        {
            using var http = new HttpClient { BaseAddress = cloud.Node.Address };
            using var request = new HttpRequestMessage(new HttpMethod(address.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods[0]), address.RoutePattern.RawText);
            request.Headers.Add(Engine.Sync.SyncHeaders.BusinessId, $"{other}");
            request.Headers.Add(Engine.Sync.SyncHeaders.SiteId, $"{otherSite}");
            request.Headers.Add(Engine.Sync.SyncHeaders.NodeId, $"{cloud.Pair.Sender.NodeId}");
            request.Headers.Add(Engine.Sync.SyncHeaders.SiteKey, cloud.Pair.Sender.Key.Reveal());
            using var answer = await http.SendAsync(request, Cancel);
            Assert.Equal("sync.unknown-site", (await answer.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task Ids_of_another_business_inside_a_request_find_nothing()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        var other = Guid.NewGuid();
        var otherSite = await cloud.AddSiteAsync(other, "Other");

        Assert.Equal("report.site-unknown", await owner.RefusalAsync("queries/RunReport", new { name = "SalesSummary", siteIds = new[] { owner.Site, otherSite }, from = "2026-12-28", to = "2026-12-28" }));
        Assert.Single((await owner.AskAsync("ListSites")).EnumerateArray());

        owner.Site = otherSite;
        foreach (var operation in new[] { "queries/ListSites", "queries/ListItems", "queries/ReadOpenDay" })
            Assert.Equal("settings.missing", await owner.RefusalAsync(operation, new { }));
        Assert.Equal("settings.missing", await owner.RefusalAsync("commands/RemoveStaffMember", new { userId = Guid.NewGuid() }));
    }

    [Fact]
    public async Task An_owner_uses_all_sites_of_the_business_where_they_are_an_owner()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        var second = await cloud.AddSiteAsync(owner.Business, "Second");
        Assert.Equal(["Main site", "Second"], (await owner.AskAsync("ListSites")).EnumerateArray().Select(s => s.GetProperty("name").GetString()));

        owner.Site = second;
        using (var site = await owner.PostAsync("/v1/site?language=ur", null, "GET"))
            Assert.Contains("آئٹم", await site.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);

        // At the second site, someone else becomes the only owner.
        await using (var transaction = await cloud.Pair.CloudDatabase.BeginAsync(owner.Business, second, Cancel))
        {
            var settings = (await transaction.Settings.FindLatestAsync(Cancel))!;
            await transaction.Settings.AddAsync(
                settings with { Staff = [new StaffMember(owner.User, "Ayesha", StaffRole.Manager), new StaffMember(Guid.NewGuid(), "Bilal", StaffRole.Owner)] }, Cancel);
            await transaction.CommitAsync();
        }

        Assert.Equal("online.owners-only", await owner.RefusalAsync("queries/ReadOpenDay", new { }));
        using var refused = await owner.PostAsync("/v1/site", null, "GET");
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, refused.StatusCode);
    }

    [Fact]
    public async Task Signing_in_works_and_says_nothing_about_which_names_exist()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        using var second = cloud.Open();
        var wrong = await second.DoAsync("SignInWithPassword", new { signInName = "nobody@example.com", password = "wrong", secondStep = "000000" });
        var known = await second.DoAsync("SignInWithPassword", new { signInName = "ayesha@example.com", password = "wrong", secondStep = "000000" });
        Assert.Equal(wrong.GetRawText(), known.GetRawText());

        Assert.Equal(1, await cloud.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM sign_ins WHERE is_ended = 0"));
        await owner.DoAsync("SignOut", new { });
        Assert.Equal("staff.signed-out", await owner.RefusalAsync("queries/ListSites", new { }));
        Assert.True(await owner.SignInAsync("AYESHA@example.com"));
        await owner.AskAsync("ListSites");
    }

    [Fact]
    public async Task Each_computer_may_try_ten_times_a_minute_also_behind_another_server()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        async Task<int> TryAsync(string from, int times)
        {
            using var browser = cloud.Open();
            browser.Http.DefaultRequestHeaders.Add("X-Forwarded-For", from);
            var refused = 0;
            for (var i = 0; i < times; i++)
            {
                using var answer = await browser.PostAsync("/v1/queries/ReadInvitation", new { });
                if (answer.StatusCode == System.Net.HttpStatusCode.TooManyRequests) refused++;
            }

            return refused;
        }

        Assert.Equal(2, await TryAsync("203.0.113.1", 12));
        Assert.Equal(0, await TryAsync("203.0.113.2", 10));
    }

    [Fact]
    public async Task A_price_and_a_member_of_staff_changed_over_the_internet_reach_the_site()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        var (pair, person) = (cloud.Pair, Guid.NewGuid());
        await owner.DoAsync("SaveItem", new { item = pair.Till.Large with { Price = new Money(1_900) } });
        await owner.DoAsync("SaveStaffMember", new { userId = person, name = " Danish ", role = "Operator" });
        Assert.Equal("staff.name-used", await owner.RefusalAsync("commands/SaveStaffMember", new { userId = Guid.NewGuid(), name = "danish", role = "Manager" }));
        Assert.Equal("staff.name-invalid", await owner.RefusalAsync("commands/SaveStaffMember", new { userId = person, name = " ", role = "Manager" }));
        Assert.Equal("settings.own-role", await owner.RefusalAsync("commands/SaveStaffMember", new { userId = owner.User, name = "Ayesha", role = "Manager" }));
        Assert.Equal("staff.unknown-person", await owner.RefusalAsync("commands/RemoveStaffMember", new { userId = Guid.NewGuid() }));

        Assert.True(await pair.DownloadAsync());
        await pair.CheckSameAsync("items");
        await pair.CheckSameAsync("site_settings");
        Assert.Equal(["Ayesha Owner", "Danish Operator", "Hamza Manager", "Sana Operator"], await ReadStaffAsync());
        Assert.Equal(1_900m, (await pair.Till.Site.AskAsync(new Engine.Contracts.Items.ListItems())).Single(i => i.ItemId == pair.Till.Large.ItemId).Price);

        await owner.DoAsync("RemoveStaffMember", new { userId = person });
        await pair.DownloadAsync();
        Assert.Equal(["Ayesha Owner", "Hamza Manager", "Sana Operator"], await ReadStaffAsync());

        async Task<IEnumerable<string>> ReadStaffAsync()
        {
            await using var transaction = await pair.Till.Site.Database.BeginAsync(pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
            return (await transaction.Settings.FindLatestAsync(Cancel))!.Staff.Select(m => $"{m.Name} {m.Role}");
        }
    }

    [Fact]
    public async Task What_the_cloud_records_itself_goes_on_after_a_restart_and_is_no_difference_to_the_site()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using (var owner = await cloud.JoinAsync()) await owner.DoAsync("SaveItem", new { item = cloud.Pair.Till.Large });
        await using (var again = await CloudNode.StartAsync(TestCloud.Options(cloud.Pair), Cancel))
        {
            using var owner = new OnlineBrowser(new OnlineCloud(cloud.Pair, again));
            await owner.JoinAsync(await cloud.InviteAsync(cloud.Pair.Sender.BusinessId, cloud.Pair.Sender.SiteId), "ayesha@example.com");
            await owner.DoAsync("SaveItem", new { item = cloud.Pair.Till.Large });
        }

        Assert.Equal(1, await cloud.Pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM audit_ends WHERE node_id = '{CloudNode.NodeId}'"));
        await TestCloud.SellAsync(cloud.Pair);
        await cloud.Pair.SendAllAsync();
        using var connection = new Engine.Sync.CloudConnection(cloud.Node.Address, cloud.Pair.Sender);
        Assert.Empty((await TestCloud.Sender(cloud.Pair, connection).CompareIfDueAsync(Cancel))!);
    }

    [Fact]
    public async Task An_invitation_needs_the_name_of_an_owner_and_says_who_they_are()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        var (options, sender) = (TestCloud.Options(cloud.Pair), cloud.Pair.Sender);
        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => CloudNode.InviteAsync(options, sender.BusinessId, sender.SiteId, "Hamza", Cancel));
        Assert.Contains("Ayesha", refusal.Message, StringComparison.Ordinal);
        Assert.StartsWith($"/#/join/{sender.BusinessId}/{sender.SiteId}/", await CloudNode.InviteAsync(options, sender.BusinessId, sender.SiteId, "AYESHA", Cancel), StringComparison.Ordinal);
    }
}
