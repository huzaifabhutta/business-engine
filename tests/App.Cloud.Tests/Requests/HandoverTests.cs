using System.Diagnostics;
using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Runtime.Requests;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;
using Engine.Sync;

namespace App.Cloud.Tests.Requests;

public sealed class HandoverTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_request_reaches_the_site_within_a_second_and_leaves_it_as_fast_when_the_customer_withdraws_it()
    {
        await using var site = await HandoverSite.StartAsync(server);
        for (var i = 0; i < 3; i++)
        {
            var id = await site.RequestAsync();
            var arrived = await HandoverSite.UntilAsync(async () => (await site.AskAsync(new ListRequests())).Any(r => r.Content.OrderId == id), 8, "It never arrived.");
            Assert.Equal(RequestState.Withdrawn, await site.WithdrawAsync(id));
            var left = await HandoverSite.UntilAsync(async () => (await site.AskAsync(new ListRequests())).Count == 0, 8, "It never left.");
            Assert.InRange(arrived, TimeSpan.Zero, TimeSpan.FromSeconds(1));
            Assert.InRange(left, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }
    }

    [Fact]
    public async Task What_the_staff_answer_reaches_the_customer_within_a_second_and_only_accepted_orders_are_made()
    {
        await using var site = await HandoverSite.StartAsync(server);
        var (wanted, unwanted) = (await site.RequestAsync(), await site.RequestAsync());
        await HandoverSite.UntilAsync(async () => (await site.AskAsync(new ListRequests())).Count == 2, 8, "They never arrived.");

        // One after the other, because the end of one also brings the news of the other.
        foreach (var (id, isWanted, state) in new[] { (unwanted, false, RequestState.Refused), (wanted, true, RequestState.Accepted) })
        {
            await site.SendAsync(new AnswerRequest(id, isWanted, isWanted ? null : "Too busy"));
            var answered = await HandoverSite.UntilAsync(async () => await site.StateAsync(id) == state, 8, "The cloud never heard it.");
            var confirmed = await HandoverSite.UntilAsync(async () => (await site.AskAsync(new ListRequests())).All(r => r.Content.OrderId != id), 8, "It still waits.");
            Assert.InRange(answered + confirmed, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(wanted, Assert.Single(await site.AskAsync(new ListOpenOrders())).Content.OrderId);

        // The cloud keeps telling the site until the order itself has come back.
        await HandoverSite.UntilAsync(async () => await site.Pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM orders WHERE order_id = '{wanted}'") == 1, 8, "The order did not come back.");
        Assert.Equal(0, await site.Pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM orders WHERE order_id = '{unwanted}'"));
    }

    [Fact]
    public async Task The_customer_sees_each_step_of_the_order_within_three_seconds()
    {
        await using var site = await HandoverSite.StartAsync(server);
        var (business, place) = (site.Pair.Sender.BusinessId, site.Pair.Sender.SiteId);
        Assert.True(await site.Cloud.Requests.IsOpenAsync(business, place, Cancel));
        Assert.Null(await site.Cloud.Requests.FindAsync(business, place, Guid.NewGuid(), Cancel));
        var id = await site.RequestAsync();
        Assert.Equal((RequestState.Requested, null), await ReadAsync());
        await HandoverSite.UntilAsync(async () => (await site.AskAsync(new ListRequests())).Count == 1, 8, "It never arrived.");

        await StepAsync(FulfilmentStatus.Accepted, () => site.SendAsync(new AnswerRequest(id, true, null)));
        await StepAsync(FulfilmentStatus.Ready, () => site.SendAsync(new ChangeFulfilment(id, FulfilmentStatus.Ready, null, null)));
        await StepAsync(FulfilmentStatus.Cancelled, () => site.SendAsync(new ChangeFulfilment(id, FulfilmentStatus.Cancelled, null, "The oven broke")));

        async Task StepAsync(FulfilmentStatus status, Func<Task> work)
        {
            await work();
            var took = await HandoverSite.UntilAsync(async () => await ReadAsync() == (RequestState.Accepted, status), 8, $"The cloud never showed {status}.");
            Assert.InRange(took, TimeSpan.Zero, TimeSpan.FromSeconds(3));
        }

        async Task<(RequestState, FulfilmentStatus?)> ReadAsync() =>
            await site.Cloud.Requests.FindAsync(business, place, id, Cancel) is { } status ? (status.State, status.Progress) : default;
    }

    [Fact]
    public async Task The_cloud_holds_a_question_until_something_changes_or_time_runs_out()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.SendAllAsync();
        var options = SyncSenderTests.Options(pair) with { RequestHold = TimeSpan.FromSeconds(1) };
        await using var cloud = await CloudNode.StartAsync(options, Cancel);
        using var connection = new CloudConnection(cloud.Address, pair.Sender);
        Task<RequestList> AskAsync(string? known) => connection.AskForRequestsAsync(new RequestQuestion([], known), Cancel);

        // The first question is answered at once, and a second one that knows everything is held.
        var empty = await AskAsync(null);
        Assert.Empty(empty.Requests);
        var start = Stopwatch.GetTimestamp();
        Assert.Equal(empty.Version, (await AskAsync(empty.Version)).Version);
        Assert.InRange(Stopwatch.GetElapsedTime(start), TimeSpan.FromSeconds(0.9), TimeSpan.FromSeconds(5));

        var line = Till.Line(pair.Till.Large, 1);
        var order = new OrderDraft(Guid.NewGuid(), "web", [line], new Fulfilment(FulfilmentMethod.Pickup, null, null, null), []);
        var by = await cloud.Requests.RequestAsync(pair.Sender.BusinessId, pair.Sender.SiteId, order, Cancel);
        var one = await AskAsync(empty.Version);
        Assert.Equal((order.OrderId, by, false), (Assert.Single(one.Requests).Content.OrderId, one.Requests[0].AnswerBy, one.Requests[0].IsAccepted));

        // Nobody answers. The site hears so without any change in the cloud.
        pair.Till.Site.Time.Now = by - TimeSpan.FromMilliseconds(100);
        var held = AskAsync(one.Version);
        await Task.Delay(50, Cancel);
        pair.Till.Site.Time.Now = by;
        start = Stopwatch.GetTimestamp();
        Assert.Empty((await held).Requests);
        Assert.InRange(Stopwatch.GetElapsedTime(start), TimeSpan.Zero, TimeSpan.FromSeconds(0.8));
    }

    [Fact]
    public async Task Only_a_site_with_its_own_key_hears_of_orders()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), Cancel);
        await pair.SendAllAsync();
        using var stranger = new CloudConnection(cloud.Address, pair.Sender with { Key = new SecretText(new string('x', 64)) });
        var refusal = await Assert.ThrowsAsync<CloudRefusedException>(() => stranger.AskForRequestsAsync(new RequestQuestion([], null), Cancel));
        Assert.Equal("sync.unknown-site", refusal.Code);
        Assert.Equal(0, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM sync_sites WHERE asked_at IS NOT NULL"));
    }
}
