using System.Text.Json;
using App.Cloud.Online;
using App.Web.Identity;
using Engine.Contracts.Security;
using Engine.Runtime.Security;
using Engine.Storage.Tests;

namespace App.Cloud.Tests.Online;

public sealed class SupportTests(PostgresServer server)
{
    private const string Key = "key-of-bilal";

    private static readonly IReadOnlyList<SupportMember> Members = SupportMember.Read(
        $"Bilal={LongSecret.Hash(new SecretText(Key))};Sana={LongSecret.Hash(new SecretText("key-of-sana"))}");

    [Fact]
    public async Task Nobody_opens_a_business_without_both_the_code_of_its_owner_and_a_key_of_support()
    {
        await using var cloud = await OnlineCloud.StartAsync(server, Members);
        using var owner = await cloud.JoinAsync();
        using var support = cloud.Open();

        // Before the owner allows it, no code works.
        Assert.Equal("support.not-allowed", await support.RefusalAsync("commands/VisitAsSupport", Visit("AAAA-BBBB-CCCC")));
        var code = await AllowAsync(owner);
        Assert.Matches("^[A-Z2-7]{4}-[A-Z2-7]{4}-[A-Z2-7]{4}$", code);

        Assert.Equal("support.not-allowed", await support.RefusalAsync("commands/VisitAsSupport", Visit(code, key: "key-of-nobody")));
        Assert.Equal("support.not-allowed", await support.RefusalAsync("commands/VisitAsSupport", Visit("AAAA-BBBB-CCCC")));
        Assert.Equal("support.reason-missing", await support.RefusalAsync("commands/VisitAsSupport", Visit(code, reason: "  ab  ")));
        Assert.Empty((await owner.AskAsync("ReadSupport")).GetProperty("visits").EnumerateArray());

        // Read out on the phone, it is typed in small letters and without lines.
        await support.VisitAsync(Visit(code.Replace("-", " ", StringComparison.Ordinal).ToLowerInvariant()));
        Assert.Equal(owner.Business, support.Business);
    }

    [Fact]
    public async Task A_visitor_sees_the_reports_but_changes_nothing()
    {
        await using var cloud = await OnlineCloud.StartAsync(server, Members);
        using var owner = await cloud.JoinAsync();
        using var support = cloud.Open();
        await support.VisitAsync(Visit(await AllowAsync(owner)));

        Assert.Single((await support.AskAsync("ReadNight", new { date = (string?)null })).GetProperty("sites").EnumerateArray());
        foreach (var command in new[] { "ApplySettings", "AllowSupport", "EndSupport", "InviteOwner", "CreateConnectionCode", "CopyReceipt", "RemoveStaffMember", "SignOut", "EnterSettlement", "ImportSettlements", "SaveSettlementTerms", "MatchSettlement", "UndoSettlementMatch", "SetSettlementAside", "BringSettlementBack" })
            Assert.Equal("support.only-looks", await support.RefusalAsync($"commands/{command}", new { }));

        // Leaving out the ID of the command does not make it a question.
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/commands/EndSupport") { Content = new StringContent("{}", null, "application/json") };
        foreach (var (name, value) in new[]
        {
            (RequestHeaders.BusinessId, $"{support.Business}"), (RequestHeaders.SiteId, $"{support.Site}"),
            (RequestHeaders.SignInCode, support.Code!), (RequestHeaders.CommandId, $"{Guid.Empty}"),
        })
        {
            request.Headers.Add(name, value);
        }

        using var answer = await support.Http.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.False(answer.IsSuccessStatusCode);
        Assert.NotEqual(JsonValueKind.Null, (await owner.AskAsync("ReadSupport")).GetProperty("allowedUntil").ValueKind);
    }

    [Fact]
    public async Task A_page_that_an_owner_arranged_online_changes_nothing_at_the_site_and_a_visitor_only_looks_at_it()
    {
        await using var cloud = await OnlineCloud.StartAsync(server, Members);
        using var owner = await cloud.JoinAsync();
        await owner.DoAsync("SavePageLayout", new { page = "dashboard", blocks = new[] { new { name = "hours", width = 6, isHidden = false } } });
        Assert.Equal("hours", (await owner.AskAsync("ReadPageLayout", new { page = "dashboard" })).GetProperty("blocks")[0].GetProperty("name").GetString());
        Assert.Equal(0, await cloud.Pair.Till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM page_layouts"));

        using var support = cloud.Open();
        await support.VisitAsync(Visit(await AllowAsync(owner)));

        // Whoever helps sees the page as the owner sees it.
        Assert.Equal(1, (await support.AskAsync("ReadPageLayout", new { page = "dashboard" })).GetProperty("blocks").GetArrayLength());
        Assert.Equal("support.only-looks", await support.RefusalAsync("commands/SavePageLayout", new { page = "dashboard" }));
    }

    [Fact]
    public async Task A_visitor_sees_no_other_business()
    {
        await using var cloud = await OnlineCloud.StartAsync(server, Members);
        using var owner = await cloud.JoinAsync();
        using var support = cloud.Open();
        await support.VisitAsync(Visit(await AllowAsync(owner)));

        var other = Guid.NewGuid();
        support.Site = await cloud.AddSiteAsync(other, "Other business");
        support.Business = other;
        Assert.Equal("staff.signed-out", await support.RefusalAsync("queries/ReadNight", new { date = (string?)null }));
    }

    [Fact]
    public async Task Each_visit_is_recorded_with_name_and_reason_and_cannot_be_removed()
    {
        await using var cloud = await OnlineCloud.StartAsync(server, Members);
        using var owner = await cloud.JoinAsync();
        using var support = cloud.Open();
        var code = await AllowAsync(owner);
        await support.VisitAsync(Visit(code, reason: "The tax looks wrong"));
        cloud.Time.Now += TimeSpan.FromMinutes(5);
        await support.VisitAsync(Visit(code, "key-of-sana", "Checking it again"));

        var visits = (await owner.AskAsync("ReadSupport")).GetProperty("visits").EnumerateArray().Select(v => $"{v.GetProperty("visitor").GetString()}: {v.GetProperty("reason").GetString()}");
        Assert.Equal(["Sana: Checking it again", "Bilal: The tax looks wrong"], visits);
        Assert.Equal(2, await cloud.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM audit_entries WHERE action = 'support.visited'"));
        Assert.Equal(1, await cloud.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM audit_entries WHERE action = 'support.allowed'"));

        // The cloud itself may only add visits.
        foreach (var change in new[] { "DELETE FROM support_visits", "UPDATE support_visits SET reason = 'x'" })
            await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() => cloud.Pair.Cloud.ExecuteAsync(change, owner.Business));

        // The code itself is nowhere, not even in the saved answer of the command.
        Assert.Equal(0, await cloud.Pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM support_permissions WHERE code_hash LIKE '%{code}%'"));
        Assert.Equal(0, await cloud.Pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM audit_entries a WHERE a::text LIKE '%{code}%'"));
    }

    [Fact]
    public async Task A_visit_ends_with_the_permission()
    {
        await using var cloud = await OnlineCloud.StartAsync(server, Members);
        using var owner = await cloud.JoinAsync();
        using var support = cloud.Open();

        // The owner ends it.
        var first = await AllowAsync(owner);
        await support.VisitAsync(Visit(first));
        await owner.DoAsync("EndSupport", new { });
        await CheckOutAsync(first);

        // A new permission ends the one before it.
        var second = await AllowAsync(owner);
        await support.VisitAsync(Visit(second));
        var third = await AllowAsync(owner);
        await CheckOutAsync(second);

        // After 24 hours it ends by itself.
        await support.VisitAsync(Visit(third));
        cloud.Time.Now += TimeSpan.FromHours(24) - TimeSpan.FromSeconds(1);
        await support.AskAsync("ReadNight", new { date = (string?)null });
        cloud.Time.Now += TimeSpan.FromSeconds(1);
        await CheckOutAsync(third);
        Assert.Equal(JsonValueKind.Null, (await owner.AskAsync("ReadSupport")).GetProperty("allowedUntil").ValueKind);

        async Task CheckOutAsync(string code)
        {
            Assert.Equal("staff.signed-out", await support.RefusalAsync("queries/ReadNight", new { date = (string?)null }));
            Assert.Equal("support.not-allowed", await support.RefusalAsync("commands/VisitAsSupport", Visit(code)));
        }
    }

    [Theory]
    [InlineData("Bilal")]
    [InlineData("Bilal=short")]
    [InlineData("=0000000000000000000000000000000000000000000000000000000000000000")]
    public void A_wrong_list_of_support_stops_the_start(string text) => Assert.Throws<FormatException>(() => SupportMember.Read(text));

    [Fact]
    public void Without_a_list_there_is_no_support() => Assert.Empty(SupportMember.Read(null));

    private static object Visit(string code, string key = Key, string reason = "The owner called us") => new { key, code, reason };

    private static async Task<string> AllowAsync(OnlineBrowser owner) => (await owner.DoAsync("AllowSupport", new { })).GetProperty("code").GetString()!;
}
