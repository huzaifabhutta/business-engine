using System.Text.Json;
using App.Web.Answers;
using App.Web.Json;
using Engine.Contracts.Commands;
using Engine.Contracts.Events;
using Microsoft.AspNetCore.Http;

namespace App.Web.Changes;

/// <summary>Sends a screen the number and type of each change as it happens, in the format of server-sent events.</summary>
/// <param name="signal">Wakes up when something changed.</param>
/// <param name="isClosing">Whether the program closes soon.</param>
/// <param name="time">The clock.</param>
internal sealed class ChangeStream(ChangeSignal signal, Func<bool> isClosing, TimeProvider time)
{
    /// <summary>After this time without a change, the person is checked again, and the screen sees that the connection still works.</summary>
    private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(15);

    /// <summary>Sends until the screen or the program stops, or the person may no longer see it.</summary>
    /// <param name="response">Where to send.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="after">The last number that the screen knows.</param>
    /// <param name="ask">Identifies the person again each time, and then asks.</param>
    /// <param name="cancel">Stops.</param>
    public async Task SendAsync(
        HttpResponse response, Guid siteId, long? after, Func<ListChanges, Task<ChangeList>> ask, CancellationToken cancel)
    {
        var next = signal.NextAsync(siteId);
        var list = await ask(new ListChanges(after));

        response.ContentType = "text/event-stream";
        response.Headers.CacheControl = "no-store";
        await WriteAsync(response, "start", new { list.NodeId, list.Latest }, null, cancel);

        // A number from another computer can be too high. The screen sees the node in "start", and we go on from here.
        var known = Math.Min(after ?? list.Latest, list.Latest);
        while (true)
        {
            foreach (var change in list.Changes)
            {
                await WriteAsync(response, "change", change, change.Sequence, cancel);
                known = change.Sequence;
            }

            await response.Body.FlushAsync(cancel);

            // It can have been said before this screen connected, and then no signal comes any more.
            if (known >= list.Latest && !isClosing()) await WaitAsync(response, next, cancel);
            next = signal.NextAsync(siteId);
            if (isClosing())
            {
                await WriteAsync(response, "closing", new { }, null, cancel);
                return;
            }

            try
            {
                list = await ask(new ListChanges(known));
            }
            catch (CommandRefusedException refused)
            {
                await WriteAsync(response, "refused", new Refusal(refused.Code, refused.Message), null, cancel);
                return;
            }
        }
    }

    private async Task WaitAsync(HttpResponse response, Task next, CancellationToken cancel)
    {
        try
        {
            await next.WaitAsync(Quiet, time, cancel);
        }
        catch (TimeoutException)
        {
            await response.WriteAsync(": nothing new\n\n", cancel);
        }
    }

    private static Task WriteAsync(HttpResponse response, string type, object data, long? id, CancellationToken cancel) => response.WriteAsync(
        $"{(id is null ? string.Empty : FormattableString.Invariant($"id: {id}\n"))}event: {type}\ndata: {JsonSerializer.Serialize(data, ApiJson.Options)}\n\n",
        cancel);
}
