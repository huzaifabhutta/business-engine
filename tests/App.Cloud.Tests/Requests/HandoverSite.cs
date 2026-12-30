using App.Site;
using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using Engine.Contracts.Orders;
using Engine.Contracts.Queries;
using Engine.Contracts.Sales;
using Engine.Runtime.Requests;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;
using Modules.Restaurant;

namespace App.Cloud.Tests.Requests;

/// <summary>The program of a site and the program of the cloud, connected as in real life.</summary>
internal sealed class HandoverSite(SyncPair pair, CloudNode cloud, SiteNode site) : IAsyncDisposable
{
    public SyncPair Pair => pair;

    public CloudNode Cloud => cloud;

    /// <summary>Where the staff find their pages.</summary>
    public Uri Address => site.Address;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static async Task<HandoverSite> StartAsync(PostgresServer server, Func<Till, Task>? prepare = null, params IModule[] others)
    {
        var pair = await SyncPair.OpenAsync(server, others);
        await pair.Till.Site.BecomeLiveAsync(Sample.Submission with { Mode = Engine.Core.Taxes.OperatingMode.Live, Registrations = new Dictionary<string, string> { ["1"] = "700001" } });
        if (prepare is not null) await prepare(pair.Till);
        var options = SyncSenderTests.Options(pair) with { Time = TimeProvider.System };
        await pair.SendAllAsync();
        var cloud = await CloudNode.StartAsync(options, Cancel);
        var folder = pair.Till.Site.Raw.Folder;
        var key = await CloudNode.AllowAsync(options, pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
        await File.WriteAllTextAsync(Path.Combine(folder, "node-id"), $"{pair.Sender.NodeId}", Cancel);
        await File.WriteAllTextAsync(Path.Combine(folder, "cloud-key"), key.Reveal(), Cancel);
        var site = await SiteNode.StartAsync(
            new SiteNodeOptions(folder) { Address = "http://127.0.0.1:0", Cloud = cloud.Address, Modules = [new RestaurantModule(), .. others] }, Cancel);
        var handover = new HandoverSite(pair, cloud, site);
        await UntilAsync(async () => await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM sync_sites WHERE asked_at IS NOT NULL") == 1, 8, "The site never asked.");
        return handover;
    }

    /// <summary>A customer asks for something.</summary>
    public async Task<Guid> RequestAsync()
    {
        var line = Till.Line(pair.Till.Large, 1);
        var order = new OrderDraft(Guid.NewGuid(), "web", [line], new Fulfilment(FulfilmentMethod.Pickup, null, null, null), Array.Empty<Payment>());
        await cloud.Requests.RequestAsync(pair.Sender.BusinessId, pair.Sender.SiteId, order, Cancel);
        return order.OrderId;
    }

    public Task<RequestState> WithdrawAsync(Guid order) => cloud.Requests.WithdrawAsync(pair.Sender.BusinessId, pair.Sender.SiteId, new WithdrawRequest(order), Cancel);

    public Task<TResult> SendAsync<TResult>(ICommand<TResult> command) =>
        site.Engine.ExecuteAsync(command, pair.Till.Site.Context() with { OccurredAt = DateTimeOffset.UtcNow }, Cancel);

    public Task<TResult> AskAsync<TResult>(IQuery<TResult> query)
    {
        var till = pair.Till.Site;
        return site.Queries.AskAsync(query, new QueryContext(till.Business, till.Site, till.Device, till.User), Cancel);
    }

    /// <summary>How the cloud says that a request ended.</summary>
    public async Task<RequestState> StateAsync(Guid order) =>
        Enum.Parse<RequestState>((await pair.Cloud.ReadAsync<string>($"SELECT state FROM order_requests WHERE order_id = '{order}'"))!);

    /// <summary>Waits until something is true, and gives how long it took. Whoever asks for a guest needs a longer pause, because phones may not ask that often.</summary>
    public static async Task<TimeSpan> UntilAsync(Func<Task<bool>> isTrue, int seconds, string otherwise, int pause = 10)
    {
        var start = TimeProvider.System.GetTimestamp();
        while (!await isTrue())
        {
            Assert.True(TimeProvider.System.GetElapsedTime(start) < TimeSpan.FromSeconds(seconds), otherwise);
            await Task.Delay(pause, Cancel);
        }

        return TimeProvider.System.GetElapsedTime(start);
    }

    public async ValueTask DisposeAsync()
    {
        await site.DisposeAsync();
        await cloud.DisposeAsync();
        await pair.DisposeAsync();
    }
}
