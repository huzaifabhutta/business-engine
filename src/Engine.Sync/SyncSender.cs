using System.Net.Sockets;
using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Core.Refusals;
using Engine.Runtime.Settings;
using Engine.Storage.Sync;

namespace Engine.Sync;

/// <summary>Sends everything that a site records to the cloud, for as long as the program runs. Selling never waits for it.</summary>
/// <param name="outbox">What still has to be sent.</param>
/// <param name="cloud">The way there.</param>
/// <param name="receive">Applies settings that came from the cloud.</param>
/// <param name="nextChange">Gives a task that ends with the next change at the site.</param>
/// <param name="wait">Waits for some time.</param>
/// <param name="choosePercent">Gives a random number from 50 to 100, so that sites do not all come back at the same moment.</param>
/// <param name="report">Gets every problem, for the log.</param>
public sealed class SyncSender(
    SiteOutbox outbox, CloudConnection cloud, Func<SettingsDownload, CancellationToken, Task> receive, Func<Task> nextChange,
    Func<TimeSpan, CancellationToken, Task> wait, Func<int> choosePercent, Action<string, Exception> report)
{
    /// <summary>What the site notes when the cloud cannot be reached.</summary>
    public const string NoConnection = "sync.no-connection";

    /// <summary>What is reported when the cloud does not have the same records.</summary>
    public const string Differences = "sync.differences";

    /// <summary>How long it waits after a change, so that what belongs together goes together.</summary>
    public static readonly TimeSpan Gathering = TimeSpan.FromMilliseconds(300);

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
                // Taken before reading, so that no change in between is missed.
                var change = nextChange();
                try
                {
                    var answer = await SendAllAsync(failures > 0 || pauses >= PausesBeforeHello, cancel).ConfigureAwait(false);

                    // Last, so that the cloud first hears what the site did with its old settings.
                    if (answer is not null) await ReceiveSettingsAsync(answer.SettingsVersion, cancel).ConfigureAwait(false);
                    (failures, pauses) = (0, answer is not null ? 0 : pauses + 1);
                    if (await CompareIfDueAsync(cancel).ConfigureAwait(false) is { Length: > 0 } differences)
                        report(Differences, new InvalidOperationException(Describe(differences)));
                }
                catch (Exception problem) when (!cancel.IsCancellationRequested)
                {
                    failures++;
                    var code = problem switch
                    {
                        CloudRefusedException refusal => refusal.Code,
                        RefusedException refusal => refusal.Code,
                        CommandRefusedException refusal => refusal.Code,
                        HttpRequestException or SocketException or OperationCanceledException or IOException or JsonException => NoConnection,
                        _ => "sync.failed",
                    };
                    report(code, problem);
                    await outbox.NoteProblemAsync(code, cancel).ConfigureAwait(false);
                }

                // A cloud in trouble is left alone, whatever happens at the site.
                if (failures > 0) await wait(WaitAfter(failures, choosePercent()), cancel).ConfigureAwait(false);
                else await PauseAsync(change, cancel).ConfigureAwait(false);
            }
        }
        catch (Exception) when (cancel.IsCancellationRequested)
        {
            // The program stops. What was not confirmed is sent again at the next start.
            // Something else can go wrong in the same moment, and must not keep the rest from stopping.
        }
    }

    /// <summary>Sends everything that waits.</summary>
    /// <param name="sayHello">Whether to ask the cloud even if nothing waits.</param>
    /// <param name="cancel">Stops between two batches, or while waiting for an answer.</param>
    /// <returns>The last answer of the cloud, or null if there was nothing to send.</returns>
    public async Task<SyncAnswer?> SendAllAsync(bool sayHello, CancellationToken cancel)
    {
        if (!await outbox.IsStartedAsync(cancel).ConfigureAwait(false)) await outbox.StartCopyAsync(cancel).ConfigureAwait(false);
        SyncAnswer? answer = null;
        while (true)
        {
            var batch = await outbox.ReadNextAsync(cancel).ConfigureAwait(false);
            if (batch is null && sayHello && answer is null) batch = await outbox.ReadPositionAsync(cancel).ConfigureAwait(false);
            if (batch is null) return answer;

            answer = await cloud.SendAsync(batch, cancel).ConfigureAwait(false);
            if (await outbox.AcceptAsync(answer, cancel).ConfigureAwait(false)) continue;

            // The cloud has less than it once confirmed, for example because it had to use a backup.
            await outbox.StartCopyAsync(cancel).ConfigureAwait(false);
        }
    }

    /// <summary>Gets the settings of the cloud if they are newer, and once a day all of them.</summary>
    /// <param name="newest">The newest version, as the cloud said.</param>
    /// <param name="cancel">Stops waiting. The site then keeps the settings that it has.</param>
    /// <returns>Whether there was something to get.</returns>
    public async Task<bool> ReceiveSettingsAsync(long newest, CancellationToken cancel)
    {
        if (await outbox.FindSettingsToAskForAsync(newest, cancel).ConfigureAwait(false) is not { } after) return false;
        await receive(await cloud.ReadSettingsAsync(after, cancel).ConfigureAwait(false), cancel).ConfigureAwait(false);
        return true;
    }

    /// <summary>Compares the records of the site with those of the cloud, once a day and only when nothing waits.</summary>
    /// <param name="cancel">Stops the comparison.</param>
    /// <returns>The differences, or null if nothing was compared.</returns>
    public async Task<SyncDifference[]?> CompareIfDueAsync(CancellationToken cancel)
    {
        if (!await outbox.IsComparisonDueAsync(cancel).ConfigureAwait(false)
            || await outbox.ReadFiguresAsync(cancel).ConfigureAwait(false) is not { } figures)
        {
            return null;
        }

        var differences = await cloud.CompareAsync(figures, cancel).ConfigureAwait(false);
        await outbox.NoteComparisonAsync(differences.Length, cancel).ConfigureAwait(false);
        return differences;
    }

    /// <summary>Waits for the next change, but not longer than usual.</summary>
    private async Task PauseAsync(Task change, CancellationToken cancel)
    {
        using var enough = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var pause = wait(Pause, enough.Token);
        if (await Task.WhenAny(pause, change).ConfigureAwait(false) == pause)
        {
            await pause.ConfigureAwait(false);
            return;
        }

        await enough.CancelAsync().ConfigureAwait(false);
        await pause.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await wait(Gathering, cancel).ConfigureAwait(false);
    }

    private static string Describe(SyncDifference[] differences) => $"{differences.Length} differences between site and cloud: "
        + string.Join("; ", differences.Take(10).Select(d => $"{d.Figure} in {d.Table} of {d.BusinessDate}: {d.AtSite} at the site, {d.InCloud} in the cloud"));
}
