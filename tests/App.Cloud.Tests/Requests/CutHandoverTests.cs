using System.Collections.Concurrent;
using Engine.Contracts.Commands;
using Engine.Contracts.Orders;
using Engine.Runtime.Requests;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;
using Engine.Sync;

namespace App.Cloud.Tests.Requests;

[Trait("Speed", "Slow")]
public sealed class CutHandoverTests(PostgresServer server)
{
    private const int Customers = 4;
    private TaskCompletionSource _change = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task However_often_the_connection_is_cut_each_order_ends_in_one_way_that_both_sides_agree_on()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.SendAllAsync();

        // The clock is moved by hand, which nobody notices who waits for real time to pass.
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair) with { RequestHold = TimeSpan.FromSeconds(1) }, Cancel);
        var line = new CutLine(new Random(26));
        using var connection = new CloudConnection(cloud.Address, pair.Sender, line);
        var problems = new ConcurrentQueue<Exception>();
        var receiver = new RequestReceiver(
            new WaitingRequests(pair.Till.Site.Database, pair.Sender.BusinessId, pair.Sender.SiteId), connection,
            async (list, _) =>
            {
                await pair.Till.Site.Engine.ExecuteAsync(new ReceiveRequests(list.Requests) { Calls = list.Calls }, pair.Till.Site.Context() with { UserId = Guid.Empty }, Cancel);
                Interlocked.Exchange(ref _change, new(TaskCreationOptions.RunContinuationsAsynchronously)).SetResult();
            },
            () => _change.Task, (_, stop) => Task.Delay(1, stop), () => 50, problems.Enqueue);
        using var end = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var work = receiver.RunAsync(end.Token);

        var told = new ConcurrentDictionary<Guid, RequestState>();
        try
        {
            await Task.WhenAll(Enumerable.Range(0, Customers).Select(c => OrderAsync(new Random(c))));
            line.IsSharp = false;

            // Whatever is still open ends now, and the orders come back with the other records.
            pair.Till.Site.Time.Now += OrderRequest.AnswerWithin + OrderRequest.Margin;
            await HandoverSite.UntilAsync(
                async () => (await pair.Till.Site.AskAsync(new ListRequests())).Count == 0 && await CountAsync("state = 'Accepted'") == await PlacedAsync(), 20, "Something is still open.");
            await SyncSenderTests.Sender(pair, connection).SendAllAsync(sayHello: true, Cancel);
        }
        finally
        {
            await end.CancelAsync();
            await work;
        }

        Assert.Empty(problems);
        Assert.True(line.Cuts.Sum() >= 200, $"There were only {line.Cuts.Sum()} cuts.");
        Assert.All(line.Cuts, count => Assert.InRange(count, 10, 200));
        var ends = new Dictionary<RequestState, int>();
        foreach (var (id, heard) in told)
        {
            var state = await StateAsync(id);
            ends[state] = ends.GetValueOrDefault(state) + 1;

            // What a customer has read once stays true.
            Assert.True(heard == RequestState.Requested || heard == state, $"The customer heard {heard}, and then it was {state}.");
            var made = state == RequestState.Accepted ? 1 : 0;
            Assert.Equal(made, await pair.Till.Site.Raw.ReadAsync<int>($"SELECT COUNT(*) FROM orders WHERE order_id = '{id}' COLLATE NOCASE"));
            Assert.Equal(made, await pair.Till.Site.Raw.ReadAsync<int>($"SELECT COUNT(*) FROM events WHERE type = 'order.placed' AND payload_json LIKE '%{id}%'"));
            Assert.Equal(made, await pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM orders WHERE order_id = '{id}'"));
        }

        TestContext.Current.SendDiagnosticMessage($"{told.Count} orders, cuts: {string.Join(", ", line.Cuts)}, ends: {string.Join(", ", ends)}");
        RequestState[] all = [RequestState.Accepted, RequestState.Refused, RequestState.Withdrawn, RequestState.TimedOut];
        Assert.All(all, state => Assert.True(ends.GetValueOrDefault(state) >= 2, $"Only {ends.GetValueOrDefault(state)} ended as {state}."));

        async Task OrderAsync(Random random)
        {
            while (line.Cuts.Sum() < 200)
            {
                var order = new OrderDraft(
                    Guid.NewGuid(), "web", [Till.Line(pair.Till.Large, 1)], new Fulfilment(FulfilmentMethod.Pickup, null, null, null), []);
                if (!await TryAsync(() => cloud.Requests.RequestAsync(pair.Sender.BusinessId, pair.Sender.SiteId, order, Cancel), "request.site-closed"))
                {
                    await Task.Delay(2, Cancel);
                    continue;
                }

                var id = order.OrderId;
                told[id] = RequestState.Requested;
                var (staff, customer, minutes) = (random.Next(4), random.Next(4), random.Next(12));
                var answer = AnswerAsync(id, staff, random.Next(10));

                // Some change their mind at once, and some after the staff have answered.
                if (customer == 1) await answer;
                if (customer < 2)
                {
                    await Task.Delay(random.Next(20), Cancel);
                    told[id] = await cloud.Requests.WithdrawAsync(pair.Sender.BusinessId, pair.Sender.SiteId, new WithdrawRequest(id), Cancel);
                }

                // Sometimes nobody comes for a while.
                if (minutes == 0) pair.Till.Site.Time.Now += OrderRequest.AnswerWithin + OrderRequest.Margin;
                await answer;
            }
        }

        async Task AnswerAsync(Guid id, int staff, int milliseconds)
        {
            // One of four is never answered. The others are, as soon as the staff see them.
            for (var i = 0; staff > 0 && i < 100; i++)
            {
                if ((await pair.Till.Site.AskAsync(new ListRequests())).Any(r => r.Content.OrderId == id))
                {
                    await Task.Delay(milliseconds, Cancel);
                    if (await TryAsync(() => pair.Till.SendAsync(new AnswerRequest(id, staff > 1, staff > 1 ? null : "Too busy")), "request.ended"))
                        Interlocked.Exchange(ref _change, new(TaskCreationOptions.RunContinuationsAsynchronously)).SetResult();
                    return;
                }

                await Task.Delay(2, Cancel);
            }
        }

        async Task<RequestState> StateAsync(Guid id) =>
            await pair.Cloud.ReadAsync<string>($"SELECT state FROM order_requests WHERE order_id = '{id}'") is var state && state == "Requested"
                ? RequestState.TimedOut : Enum.Parse<RequestState>(state!);
        Task<int> CountAsync(string where) => pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM order_requests WHERE {where}");
        Task<int> PlacedAsync() => pair.Till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM orders");
    }

    /// <summary>Does something that may be too late.</summary>
    private static async Task<bool> TryAsync<T>(Func<Task<T>> run, string expected)
    {
        try
        {
            await run();
            return true;
        }
        catch (CommandRefusedException refusal) when (refusal.Code == expected)
        {
            return false;
        }
    }
}
