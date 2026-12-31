using System.Net.Sockets;
using Engine.Runtime.Requests;

namespace Engine.Sync;

/// <summary>
/// Gets orders and calls from the internet for a site, and brings the answers of the staff to the cloud, for as long as the program runs. Only the cloud
/// decides what counts, so whatever is cut off is simply asked again.
/// </summary>
/// <param name="waiting">What waits at the site.</param>
/// <param name="cloud">The way there.</param>
/// <param name="receive">Applies a list of the cloud.</param>
/// <param name="nextChange">Gives a task that ends with the next change at the site.</param>
/// <param name="wait">Waits for some time.</param>
/// <param name="choosePercent">Gives a random number from 50 to 100, so that sites do not all come back at the same moment.</param>
/// <param name="report">Gets every problem, for the log.</param>
public sealed class RequestReceiver(
    WaitingRequests waiting, CloudConnection cloud, Func<RequestList, CancellationToken, Task> receive, Func<Task> nextChange,
    Func<TimeSpan, CancellationToken, Task> wait, Func<int> choosePercent, Action<Exception> report)
{
    /// <summary>The longest time between two tries. A site is closed for customers until it asks again.</summary>
    public static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(30);

    /// <summary>Asks until it is stopped.</summary>
    /// <param name="cancel">Stops it.</param>
    /// <returns>A task that ends when it was stopped.</returns>
    public async Task RunAsync(CancellationToken cancel)
    {
        var failures = 0;
        string? known = null;
        try
        {
            while (true)
            {
                try
                {
                    // Null when the staff answered meanwhile. Then the next question brings what they said.
                    if (await AskAsync(known, cancel).ConfigureAwait(false) is { } list)
                    {
                        if (await waiting.IsNewsAsync(list, cancel).ConfigureAwait(false)) await receive(list, cancel).ConfigureAwait(false);
                        known = list.Version;
                    }

                    failures = 0;
                }
                catch (Exception problem) when (!cancel.IsCancellationRequested)
                {
                    // Nothing is missed. The cloud hears which list was the last one that was applied, and sends what it has instead.
                    failures++;
                    if (problem is not (HttpRequestException or SocketException or OperationCanceledException or IOException)) report(problem);
                    var time = SyncSender.WaitAfter(failures, choosePercent());
                    await wait(time < LongestWait ? time : LongestWait, cancel).ConfigureAwait(false);
                }
            }
        }
        catch (Exception) when (cancel.IsCancellationRequested)
        {
            // The program stops. The cloud still has everything.
            // Something else can go wrong in the same moment, and must not keep the rest from stopping.
        }
    }

    /// <summary>Asks once. The cloud waits with its reply until there is something new.</summary>
    private async Task<RequestList?> AskAsync(string? known, CancellationToken cancel)
    {
        var change = nextChange();
        var answers = await waiting.ReadAnswersAsync(cancel).ConfigureAwait(false);
        var calls = await waiting.ReadEndedCallsAsync(cancel).ConfigureAwait(false);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var reply = cloud.AskForRequestsAsync(new RequestQuestion(answers, known) { EndedCalls = calls }, stop.Token);
        while (await Task.WhenAny(reply, change).ConfigureAwait(false) != reply)
        {
            change = nextChange();
            if ((await waiting.ReadAnswersAsync(cancel).ConfigureAwait(false)).All(answers.Contains)
                && (await waiting.ReadEndedCallsAsync(cancel).ConfigureAwait(false)).All(calls.Contains))
            {
                continue;
            }

            // The staff must not wait until the cloud has something to say.
            await stop.CancelAsync().ConfigureAwait(false);
            try
            {
                return await reply.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
            {
                return null;
            }
        }

        return await reply.ConfigureAwait(false);
    }
}
