using System.Net;
using App.Cloud.Tests;
using Engine.Runtime.Requests;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sync;
using Engine.Sync;

namespace App.Cloud.Sync.Tests;

/// <summary>The internet fails in the very moment in which the program of a site stops.</summary>
public sealed class StoppedSendingTests(PostgresServer server)
{
    [Fact]
    public async Task Sending_and_receiving_end_quietly_so_that_the_rest_of_the_program_can_stop_too()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await RunAsync(pair, (connection, stop) => TestCloud.Sender(pair, connection).RunAsync(stop));
        await RunAsync(pair, (connection, stop) => new RequestReceiver(
            new WaitingRequests(pair.Till.Site.Database, pair.Sender.BusinessId, pair.Sender.SiteId), connection, (_, _) => Task.CompletedTask,
            () => new TaskCompletionSource().Task, Task.Delay, () => 50, problem => throw problem).RunAsync(stop));
    }

    private static async Task RunAsync(SyncPair pair, Func<CloudConnection, CancellationToken, Task> work)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var line = new LastMomentLine(stop);
        using var connection = new CloudConnection(new Uri("https://localhost:1"), pair.Sender, line);
        await work(connection, stop.Token).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.True(line.WasUsed);
    }

    /// <summary>The answer is a failure, and the program stops when it was read, before anybody has seen it.</summary>
    private sealed class LastMomentLine(CancellationTokenSource stop) : HttpMessageHandler
    {
        public bool WasUsed { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            WasUsed = true;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new LastContent(stop) });
        }
    }

    private sealed class LastContent(CancellationTokenSource stop) : ByteArrayContent([])
    {
        protected override void Dispose(bool disposing)
        {
            stop.Cancel();
            base.Dispose(disposing);
        }
    }
}
