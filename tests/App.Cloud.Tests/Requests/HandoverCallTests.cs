using Engine.Contracts.Calls;
using Engine.Runtime.Calls;
using Engine.Runtime.Requests;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sync;
using Engine.Sync;

namespace App.Cloud.Tests.Requests;

public sealed class HandoverCallTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_call_reaches_the_site_within_a_second_and_the_cloud_hears_as_fast_that_somebody_comes()
    {
        await using var site = await HandoverSite.StartAsync(server);
        var sender = site.Pair.Sender;
        for (var i = 0; i < 3; i++)
        {
            var call = await site.Cloud.Requests.CallAsync(sender.BusinessId, sender.SiteId, new CallStaff(Guid.NewGuid(), "help", "Room 5", null), Cancel);
            var arrived = await HandoverSite.UntilAsync(async () => (await site.AskAsync(new ListCalls())).Any(c => c.CallId == call.CallId), 8, "It never arrived.");
            await site.SendAsync(new EndCall(call.CallId));
            var heard = await HandoverSite.UntilAsync(
                async () => await site.Pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM customer_calls WHERE call_id = '{call.CallId}' AND ended_at IS NOT NULL") == 1, 8, "The cloud never heard it.");
            Assert.InRange(arrived, TimeSpan.Zero, TimeSpan.FromSeconds(1));
            Assert.InRange(heard, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        await HandoverSite.UntilAsync(async () => await site.Pair.Till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM customer_calls") == 0, 8, "The site keeps calls that ended.");
    }

    [Fact]
    public async Task A_call_that_nobody_answers_leaves_the_site_without_any_other_news()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.SendAllAsync();
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair) with { RequestHold = TimeSpan.FromSeconds(5) }, Cancel);
        using var connection = new CloudConnection(cloud.Address, pair.Sender);
        Task<RequestList> AskAsync(string? known) => connection.AskForRequestsAsync(new RequestQuestion([], known), Cancel);

        var empty = await AskAsync(null);
        var call = await cloud.Requests.CallAsync(pair.Sender.BusinessId, pair.Sender.SiteId, new CallStaff(Guid.NewGuid(), "help", "Room 5", null), Cancel);
        var one = await AskAsync(empty.Version);
        Assert.Equal(call.CallId, Assert.Single(one.Calls).CallId);

        pair.Till.Site.Time.Now = call.EndsAt - TimeSpan.FromMilliseconds(100);
        var held = AskAsync(one.Version);
        await Task.Delay(50, Cancel);
        pair.Till.Site.Time.Now = call.EndsAt;
        var start = TimeProvider.System.GetTimestamp();
        Assert.Empty((await held).Calls);
        Assert.InRange(TimeProvider.System.GetElapsedTime(start), TimeSpan.Zero, TimeSpan.FromSeconds(3));
    }
}
