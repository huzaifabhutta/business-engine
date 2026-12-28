using System.Text.Json;
using Engine.Core.Refusals;
using Engine.Storage.Sync;

namespace Engine.Sync;

/// <summary>Sends everything that a site records to the cloud, for as long as the program runs. Selling never waits for it.</summary>
/// <param name="outbox">What still has to be sent.</param>
/// <param name="cloud">The way there.</param>
/// <param name="wait">Waits for some time.</param>
/// <param name="choosePercent">Gives a random number from 50 to 100, so that sites do not all come back at the same moment.</param>
/// <param name="report">Gets every problem, for the log.</param>
public sealed class SyncSender(
    SiteOutbox outbox, CloudConnection cloud, Func<TimeSpan, CancellationToken, Task> wait, Func<int> choosePercent, Action<string, Exception> report)
{
    /// <summary>What the site notes when the cloud cannot be reached.</summary>
    public const string NoConnection = "sync.no-connection";

    /// <summary>How long it waits when there is nothing to send.</summary>
    public static readonly TimeSpan Pause = TimeSpan.FromSeconds(2);

    /// <summary>The longest time between two tries.</summary>
    public static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(5);

    /// <summary>After this many pauses it says hello, so that both sides know that the connection works.</summary>
    private const int PausesBeforeHello = 30;

    /// <summary>How long to wait after some failures in a row: about 5 seconds at first, then twice as long each time.</summary>
    /// <param name="failures">How often it failed, 1 or more.</param>
    /// <param name="percent">How much of the time to wait, from 50 to 100.</param>
    /// <returns>The time.</returns>
    public static TimeSpan WaitAfter(int failures, int percent) =>
        TimeSpan.FromSeconds(Math.Min(5L << Math.Min(failures - 1, 10), (long)LongestWait.TotalSeconds)) * percent / 100;

    /// <summary>Sends until it is stopped. A site that never sent anything begins with a complete copy.</summary>
    /// <param name="cancel">Stops it.</param>
    /// <returns>A task that ends when it was stopped.</returns>
    public async Task RunAsync(CancellationToken cancel)
    {
        var (failures, pauses) = (0, PausesBeforeHello);
        try
        {
            while (true)
            {
                try
                {
                    var hasSent = await SendAllAsync(failures > 0 || pauses >= PausesBeforeHello, cancel).ConfigureAwait(false);
                    (failures, pauses) = (0, hasSent ? 0 : pauses + 1);
                }
                catch (Exception problem) when (!cancel.IsCancellationRequested)
                {
                    failures++;
                    var code = problem switch
                    {
                        CloudRefusedException refusal => refusal.Code,
                        RefusedException refusal => refusal.Code,
                        HttpRequestException or OperationCanceledException or IOException or JsonException => NoConnection,
                        _ => "sync.failed",
                    };
                    report(code, problem);
                    await outbox.NoteProblemAsync(code, cancel).ConfigureAwait(false);
                }

                await wait(failures == 0 ? Pause : WaitAfter(failures, choosePercent()), cancel).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            // The program stops. What was not confirmed is sent again at the next start.
        }
    }

    /// <summary>Sends everything that waits.</summary>
    /// <param name="sayHello">Whether to ask the cloud even if nothing waits.</param>
    /// <param name="cancel">Stops between two batches, or while waiting for an answer.</param>
    /// <returns>Whether the cloud answered.</returns>
    public async Task<bool> SendAllAsync(bool sayHello, CancellationToken cancel)
    {
        if (!await outbox.IsStartedAsync(cancel).ConfigureAwait(false)) await outbox.StartCopyAsync(cancel).ConfigureAwait(false);
        var hasSent = false;
        while (true)
        {
            var batch = await outbox.ReadNextAsync(cancel).ConfigureAwait(false);
            if (batch is null && sayHello && !hasSent) batch = await outbox.ReadPositionAsync(cancel).ConfigureAwait(false);
            if (batch is null) return hasSent;

            var answer = await cloud.SendAsync(batch, cancel).ConfigureAwait(false);
            hasSent = true;
            if (await outbox.AcceptAsync(answer, cancel).ConfigureAwait(false)) continue;

            // The cloud has less than it once confirmed, for example because it had to use a backup.
            await outbox.StartCopyAsync(cancel).ConfigureAwait(false);
        }
    }
}
