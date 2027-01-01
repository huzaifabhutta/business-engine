using System.Net;
using System.Text;
using App.Cloud.Tests.Online;
using Engine.Storage.Team;
using Engine.Storage.Tests;

namespace App.Admin.Tests;

/// <summary>Who may come in, and what they may do.</summary>
public sealed class TeamTests(PostgresServer server)
{
    private static readonly string[] OfSupport = ["ReadMe", "ListBusinesses", "ReadBusiness", "ReplaceComputer", "SignOut"];
    private static readonly string[] OfEverybody = ["SignIn", "ReadInvitation", "Join"];

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Without_signing_in_nothing_answers_and_support_is_refused_what_only_an_admin_may_do()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        await using var support = await admin.AddMemberAsync("Bilal", "Support");
        using var stranger = new HttpClient { BaseAddress = admin.Node.Address };
        Assert.Equal(OfEverybody.Order(), admin.Node.Doors.Where(d => d.Role is null).Select(d => d.Name).Order());
        Assert.Equal(OfSupport.Order(), admin.Node.Doors.Where(d => d.Role == TeamRole.Support).Select(d => d.Name).Order());
        foreach (var door in admin.Node.Doors.Where(d => d.Role is not null))
        {
            using var content = new StringContent("{}", Encoding.UTF8, "application/json");
            using var answer = await stranger.PostAsync($"/v1/{door.Name}", content, Cancel);
            Assert.Equal((door.Name, HttpStatusCode.Unauthorized), (door.Name, answer.StatusCode));
            if (door.Role == TeamRole.Admin) Assert.Equal((door.Name, "permission.missing"), (door.Name, await support.RefusalAsync(door.Name)));
        }
    }

    [Fact]
    public async Task Support_sees_how_a_business_is_but_not_what_it_paid()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        await using var support = await admin.AddMemberAsync("Bilal", "Support");
        var added = await admin.AddAsync();
        var today = DateOnly.FromDateTime(cloud.Time.Now.UtcDateTime);
        await admin.DoAsync("RecordPayment", new { paymentId = Guid.NewGuid(), businessId = added.Business, amount = 9_999, way = "Cash", paidOn = today, paidUntil = today.AddDays(-2), note = (string?)null });
        var page = await support.DoAsync("ReadBusiness", new { businessId = added.Business });
        Assert.Empty(page.GetProperty("payments").EnumerateArray());
        Assert.DoesNotContain("payment.late", $"{page}{await support.DoAsync("ListBusinesses")}", StringComparison.Ordinal);
        Assert.Contains("payment.late", $"{await admin.DoAsync("ListBusinesses")}", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_name_for_a_while_and_a_code_works_once()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        var step = admin.NextStep();
        await admin.DoAsync("SignIn", new { name = " HUMA ", password = TeamAtWork.Password, secondStep = step });
        Assert.Equal("team.sign-in-wrong", await admin.RefusalAsync("SignIn", new { name = "huma", password = TeamAtWork.Password, secondStep = step }));
        Assert.Equal("team.sign-in-wrong", await admin.RefusalAsync("SignIn", new { name = "nobody", password = TeamAtWork.Password, secondStep = "123456" }));
        for (var i = 0; i < 4; i++) Assert.Equal("team.sign-in-wrong", await admin.RefusalAsync("SignIn", new { name = "huma", password = "not the password", secondStep = admin.NextStep() }));
        Assert.Equal("team.locked", await admin.RefusalAsync("SignIn", new { name = "huma", password = TeamAtWork.Password, secondStep = admin.NextStep() }));
        cloud.Time.Now += TimeSpan.FromMinutes(15);
        await admin.SignInAsync();
    }

    [Fact]
    public async Task A_sign_in_ends_after_twelve_hours_when_signing_out_and_when_the_person_is_removed()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        cloud.Time.Now += TimeSpan.FromHours(12);
        Assert.Equal("staff.signed-out", await admin.RefusalAsync("ReadMe"));
        await admin.SignInAsync();
        await admin.DoAsync("SignOut");
        Assert.Equal("staff.signed-out", await admin.RefusalAsync("ReadMe"));

        await admin.SignInAsync();
        await using var support = await admin.AddMemberAsync("Bilal", "Support");
        await support.DoAsync("ReadMe");
        var people = (await admin.DoAsync("ListTeam")).EnumerateArray().ToDictionary(m => m.GetProperty("name").GetString()!, m => m.GetProperty("memberId").GetGuid());
        await admin.DoAsync("RemoveMember", new { memberId = people["Bilal"] });
        Assert.Equal("staff.signed-out", await support.RefusalAsync("ReadMe"));
        Assert.Equal("team.sign-in-wrong", await support.RefusalAsync("SignIn", new { name = "bilal", password = TeamAtWork.Password, secondStep = support.NextStep() }));
        Assert.Equal("team.yourself", await admin.RefusalAsync("RemoveMember", new { memberId = people["Huma"] }));
    }

    [Fact]
    public async Task A_link_to_join_works_once_and_a_new_one_replaces_the_password()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        var link = (await admin.DoAsync("AddMember", new { name = "Sana", signInName = "sana", role = "Support" })).GetProperty("link").GetString()!;
        Assert.Equal("team.name-used", await admin.RefusalAsync("AddMember", new { name = "Sana", signInName = "SANA", role = "Support" }));
        var code = link[(link.LastIndexOf('/') + 1)..];
        Assert.Equal("online.second-step-wrong", await admin.RefusalAsync("Join", new { code, password = TeamAtWork.Password, secondStep = "000000" }));
        cloud.Time.Now += TimeSpan.FromDays(7);
        Assert.Equal("online.invitation-ended", await admin.RefusalAsync("ReadInvitation", new { code }));
        await admin.SignInAsync();
        await using var other = await admin.AddMemberAsync("Omar", "Admin");
        var omar = (await admin.DoAsync("ListTeam")).EnumerateArray().Single(m => m.GetProperty("name").GetString() == "Omar").GetProperty("memberId").GetGuid();
        var again = (await admin.DoAsync("InviteMember", new { memberId = omar })).GetProperty("link").GetString()!;
        Assert.Equal("staff.signed-out", await other.RefusalAsync("ReadMe"));
        await other.JoinAsync(again);
        Assert.Equal("online.invitation-ended", await other.RefusalAsync("ReadInvitation", new { code = again[(again.LastIndexOf('/') + 1)..] }));
    }

    [Fact]
    public async Task Everything_that_was_done_is_listed_with_the_person_the_business_and_the_time()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        var added = await admin.AddAsync();
        await admin.DoAsync("StopLicence", new { businessId = added.Business, siteId = added.Site, isStopped = true });
        var actions = (await admin.DoAsync("ListActions")).EnumerateArray().Select(a => string.Join(
            '|', a.GetProperty("who"), a.GetProperty("action"), a.GetProperty("business"), a.GetProperty("site"))).ToArray();
        Assert.Equal(
            ["Huma|licence.stopped|Karachi Darbar|Gulberg", "Huma|key.created|Karachi Darbar|Gulberg", "Huma|business.added|Karachi Darbar|Gulberg", "Huma|team.joined||", "Server|team.invited||"], actions);
    }

    [Fact]
    public async Task The_browser_keeps_the_sign_in_where_no_script_and_no_other_page_reaches_it()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        using var answer = await admin.PostAsync("SignIn", new { name = "huma", password = TeamAtWork.Password, secondStep = admin.NextStep() });
        var cookie = Assert.Single(answer.Headers.GetValues("Set-Cookie"));
        foreach (var part in new[] { "httponly", "samesite=strict", "path=/v1/" }) Assert.Contains(part, cookie, StringComparison.OrdinalIgnoreCase);
        using var form = new FormUrlEncodedContent([]);
        using var refused = await admin.Http.PostAsync(new Uri("/v1/ReadMe", UriKind.Relative), form, Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
    }
}
