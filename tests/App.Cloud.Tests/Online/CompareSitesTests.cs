using System.Text.Json;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Engine.Runtime.Settings;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Findings;

namespace App.Cloud.Tests.Online;

/// <summary>An owner compares the branches of a business. It is Monday, and the clock of the sites is five hours ahead.</summary>
public sealed class CompareSitesTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Each_branch_has_the_figures_of_its_own_dashboard_and_the_time_that_they_reach()
    {
        await using var cloud = await OnlineCloud.StartAsync(server, prepare: async till =>
        {
            var weeks = new SoldWeeks(till);
            await weeks.SellAsync(Today.AddDays(-7), Today.AddDays(-7), till.Large, 4, 13);
            await weeks.SellAsync(Today.AddDays(-7), Today.AddDays(-7), till.Large, 5, 22);
            await weeks.SellAsync(Today, Today, till.Large, 6, 14);
        });
        using var owner = await cloud.JoinAsync();
        var second = await cloud.AddSiteAsync(owner.Business, "Another site");

        var sites = await ReadAsync(owner);
        Assert.Equal(["Another site", "Main site"], sites.Select(s => s.GetProperty("name").GetString()));
        Assert.Equal((second, "NeverSent", JsonValueKind.Null), (sites[0].GetProperty("siteId").GetGuid(), sites[0].GetProperty("state").GetString(), sites[0].GetProperty("lastHeardAt").ValueKind));
        Assert.Equal(0, sites[0].GetProperty("day").GetProperty("now").GetProperty("bills").GetInt32());

        // What was sold last Monday evening does not count yet, because it is afternoon.
        var day = sites[1].GetProperty("day");
        Assert.Equal((6, 4), (Bills(day, "now"), Bills(day, "before")));
        var atTheSite = await cloud.Pair.Till.Site.AskAsync(new ReadDashboard(Today));
        Assert.Equal((atTheSite.Now.Net, atTheSite.Before!.Net), (Net(day, "now"), Net(day, "before")));
        Assert.Equal(cloud.Time.Now, sites[1].GetProperty("lastHeardAt").GetDateTimeOffset(), TimeSpan.FromMinutes(2));
    }

    [Fact]
    public async Task A_branch_that_is_not_connected_is_compared_until_it_was_heard_last_and_what_it_missed_arrives_afterwards()
    {
        await using var cloud = await OnlineCloud.StartAsync(server, prepare: async till =>
        {
            var weeks = new SoldWeeks(till);
            await weeks.SellAsync(Today.AddDays(-7), Today.AddDays(-7), till.Large, 4, 13);
            await weeks.SellAsync(Today.AddDays(-7), Today.AddDays(-7), till.Large, 5, 17);
            await weeks.SellAsync(Today, Today, till.Large, 6, 14);
        });
        using var owner = await cloud.JoinAsync();
        var heard = (await ReadAsync(owner))[0].GetProperty("lastHeardAt").GetDateTimeOffset();

        // Four hours without internet. The branch goes on selling, and nobody online may take that for a bad evening.
        cloud.Time.Now += TimeSpan.FromHours(4);
        for (var i = 0; i < 3; i++) await SyncSenderTests.SellAsync(cloud.Pair);
        foreach (var figures in new[] { (await ReadAsync(owner))[0].GetProperty("day"), await owner.AskAsync("ReadDashboard", new { date = Today }) })
        {
            Assert.Equal((6, 4), (Bills(figures, "now"), Bills(figures, "before")));
            Assert.Equal(heard, figures.GetProperty("until").GetDateTimeOffset());
        }

        Assert.Equal("Silent", (await ReadAsync(owner))[0].GetProperty("state").GetString());
        Assert.Equal(heard, Assert.Single((await owner.AskAsync("ListSites")).EnumerateArray()).GetProperty("lastHeardAt").GetDateTimeOffset());

        await cloud.Pair.SendAllAsync();
        var site = (await ReadAsync(owner))[0];
        Assert.Equal((9, 9, cloud.Time.Now), (Bills(site.GetProperty("day"), "now"), Bills(site.GetProperty("day"), "before"), site.GetProperty("day").GetProperty("until").GetDateTimeOffset()));
    }

    [Fact]
    public async Task A_branch_where_somebody_else_is_the_owner_is_not_in_the_comparison()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        var second = await cloud.AddSiteAsync(owner.Business, "Second");
        await cloud.AddSiteAsync(Guid.NewGuid(), "Of another business");
        Assert.Equal(["Main site", "Second"], (await ReadAsync(owner)).Select(s => s.GetProperty("name").GetString()));

        await using (var transaction = await cloud.Pair.CloudDatabase.BeginAsync(owner.Business, second, Cancel))
        {
            var settings = (await transaction.Settings.FindLatestAsync(Cancel))!;
            await transaction.Settings.AddAsync(
                settings with { Staff = [new StaffMember(owner.User, "Ayesha", StaffRole.Manager), new StaffMember(Guid.NewGuid(), "Bilal", StaffRole.Owner)] }, Cancel);
            await transaction.CommitAsync();
        }

        Assert.Equal(["Main site"], (await ReadAsync(owner)).Select(s => s.GetProperty("name").GetString()));
    }

    private static async Task<JsonElement[]> ReadAsync(OnlineBrowser owner) => [.. (await owner.AskAsync("CompareSites", new { date = Today })).EnumerateArray()];

    private static int Bills(JsonElement day, string part) => day.GetProperty(part).GetProperty("bills").GetInt32();

    private static decimal Net(JsonElement day, string part) => decimal.Parse(day.GetProperty(part).GetProperty("net").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
}
