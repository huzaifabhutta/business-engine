using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Runtime.Calls;
using Engine.Runtime.Commands;
using Engine.Runtime.Requests;
using Engine.Runtime.Storage;
using Engine.Storage.Sync;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;

namespace Engine.Storage.Tests.Requests;

/// <summary>A cloud that has the records of a site, and takes orders for it.</summary>
internal sealed class RequestCloud(SyncPair pair) : IAsyncDisposable
{
    public SyncPair Pair => pair;

    public Till Till => pair.Till;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static async Task<RequestCloud> OpenAsync(PostgresServer server, bool hasContact = true, Func<Till, Task>? prepare = null, params IModule[] modules)
    {
        var cloud = new RequestCloud(await SyncPair.OpenAsync(server, modules));
        if (prepare is not null) await prepare(cloud.Till);
        await cloud.Pair.SendAllAsync();
        if (hasContact) await cloud.NoteContactAsync();
        return cloud;
    }

    /// <summary>What a customer wants who takes it with them.</summary>
    public static OrderDraft Draft(params SaleLine[] lines) =>
        new(Guid.NewGuid(), "web", lines, new Fulfilment(FulfilmentMethod.Pickup, null, null, null), []);

    /// <summary>One of the larger items.</summary>
    public OrderDraft Example() => Draft(Till.Line(Till.Large, 1));

    /// <summary>A program of its own in the cloud, with its own connection to the database.</summary>
    public CommandEngine CreateEngine(PostgresDatabase? database = null) => new(
        database ?? pair.CloudDatabase, Till.Site.Time, Till.Site.Modules, [new RequestOrderHandler(new SystemIdSource(Till.Site.Time)), new RequestChoicesHandler(new SystemIdSource(Till.Site.Time)), new WithdrawRequestHandler(), new AnswerRequestsHandler(), new CallStaffHandler(), new EndCallsHandler()], isOnline: true);

    /// <summary>Nobody is signed in when the cloud sends something for a customer.</summary>
    public CommandContext Context() => Till.Site.Context() with { DeviceId = Guid.NewGuid(), UserId = Guid.Empty };

    public Task<TResult> SendAsync<TResult>(ICommand<TResult> command) => CreateEngine().ExecuteAsync(command, Context(), Cancel);

    public async Task<string> RefusalAsync<TResult>(ICommand<TResult> command) => (await Assert.ThrowsAsync<CommandRefusedException>(() => SendAsync(command))).Code;

    public Task<int> AnswerAsync(Guid order, bool isAccepted, string? reason = null) => SendAsync(new AnswerRequests([new RequestAnswer(order, isAccepted, reason)]));

    /// <summary>The site asks what waits for it.</summary>
    public Task<IReadOnlyList<OrderRequest>> ReadForSiteAsync() => new CloudRequests(pair.CloudDatabase, Till.Site.Time).ReadAsync(pair.Sender, Cancel);

    public Task NoteContactAsync() => ReadForSiteAsync();

    public async Task<RequestState> StateAsync(Guid order) => (await UseAsync(t => t.Requests.FindAsync(order, Cancel)))!.StateAt(Till.Site.Time.Now);

    public async Task<T> UseAsync<T>(Func<IEngineTransaction, Task<T>> work)
    {
        await using var transaction = await pair.CloudDatabase.BeginAsync(Till.Site.Business, Till.Site.Site, Cancel);
        var result = await work(transaction);
        await transaction.CommitAsync();
        return result;
    }

    public ValueTask DisposeAsync() => pair.DisposeAsync();
}
