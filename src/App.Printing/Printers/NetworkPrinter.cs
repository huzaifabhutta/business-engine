using System.Net.Sockets;

namespace App.Printing.Printers;

/// <summary>A receipt printer with its own network address.</summary>
/// <param name="host">Its address.</param>
/// <param name="port">Nearly always 9100.</param>
/// <param name="patience">How long to wait.</param>
public sealed class NetworkPrinter(string host, int port, PrinterPatience patience) : IPrinter
{
    /// <inheritdoc/>
    public async Task<PrintResult> PrintAsync(
        IReadOnlyList<DotImage> pages, bool opensDrawer, Func<CancellationToken, Task> beforeStart, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(beforeStart);
        using var client = new TcpClient { NoDelay = true };
        if (!await TryAsync(token => client.ConnectAsync(host, port, token), patience.Connect, cancel).ConfigureAwait(false))
            return new PrintResult(PrintOutcome.NotStarted, PrinterProblem.Off);

        var stream = client.GetStream();
        await using (stream.ConfigureAwait(false))
        {
            var before = await AskAsync(stream, cancel).ConfigureAwait(false);
            if (before.IsLost) return new PrintResult(PrintOutcome.NotStarted, PrinterProblem.Off);
            if (before.Problem is not null) return new PrintResult(PrintOutcome.NotStarted, before.Problem);

            await beforeStart(cancel).ConfigureAwait(false);
            var isSent = await TryAsync(token => SendAsync(stream, pages, opensDrawer, token), patience.Print, cancel).ConfigureAwait(false);

            if (!before.HasAnswered) return isSent && await HangUpAsync(client, stream, cancel).ConfigureAwait(false) ? new PrintResult(PrintOutcome.Printed, null) : Interrupted;
            if (isSent && await FinishAsync(stream, cancel).ConfigureAwait(false)) return new PrintResult(PrintOutcome.Printed, null);

            // Some printers only know the other question. If nothing is wrong with them, they have printed.
            var after = await AskAsync(stream, cancel).ConfigureAwait(false);
            if (after.Problem is not null) return new PrintResult(PrintOutcome.MayHavePrinted, after.Problem);
            return isSent && after.HasAnswered ? new PrintResult(PrintOutcome.Printed, null) : Interrupted;
        }
    }

    private static PrintResult Interrupted { get; } = new(PrintOutcome.MayHavePrinted, PrinterProblem.Interrupted);

    private static async Task SendAsync(NetworkStream stream, IReadOnlyList<DotImage> pages, bool opensDrawer, CancellationToken cancel)
    {
        await stream.WriteAsync(PrinterCode.Start, cancel).ConfigureAwait(false);
        if (opensDrawer) await stream.WriteAsync(PrinterCode.OpenDrawer, cancel).ConfigureAwait(false);
        foreach (var page in pages)
        {
            foreach (var part in PrinterCode.Print(page)) await stream.WriteAsync(part, cancel).ConfigureAwait(false);
            await stream.WriteAsync(PrinterCode.Cut, cancel).ConfigureAwait(false);
        }
    }

    private async Task<bool> FinishAsync(NetworkStream stream, CancellationToken cancel)
    {
        var isDone = false;
        await TryAsync(
            async token =>
            {
                await stream.WriteAsync(PrinterCode.AskWhenDone, token).ConfigureAwait(false);
                while (!isDone && await ReadAsync(stream, token).ConfigureAwait(false) is { } answer) isDone = PrinterCode.IsAnswerWhenDone(answer);
            },
            patience.Print, cancel).ConfigureAwait(false);
        return isDone;
    }

    /// <summary>
    /// A simple printer never says anything. That the connection did not break before the end is all that can be known:
    /// "sent" alone would only mean that this computer has put it into its own memory.
    /// </summary>
    private async Task<bool> HangUpAsync(TcpClient client, NetworkStream stream, CancellationToken cancel)
    {
        var isLost = false;
        await TryAsync(
            async token =>
            {
                // Reading begins first. A connection that broke before the farewell would otherwise look like one that ended well.
                var answer = ReadAsync(stream, token);
                client.Client.Shutdown(SocketShutdown.Send);
                while (await answer.ConfigureAwait(false) is not null) answer = ReadAsync(stream, token);
            },
            patience.Answer, cancel, onLost: () => isLost = true).ConfigureAwait(false);
        return !isLost;
    }

    private async Task<Condition> AskAsync(NetworkStream stream, CancellationToken cancel)
    {
        var answers = new List<byte>();
        var isLost = false;
        var isWorking = await TryAsync(
            async token =>
            {
                await stream.WriteAsync(PrinterCode.AskNow, token).ConfigureAwait(false);
                while (answers.Count < 2)
                {
                    if (await ReadAsync(stream, token).ConfigureAwait(false) is not { } answer)
                    {
                        isLost = true;
                        return;
                    }

                    if (PrinterCode.IsAnswerNow(answer)) answers.Add(answer);
                }
            },
            patience.Answer, cancel, onLost: () => isLost = true).ConfigureAwait(false);
        return new Condition(isWorking && !isLost, isLost, answers.Count == 2 ? PrinterCode.FindProblem(answers[0], answers[1]) : null);
    }

    private static async Task<byte?> ReadAsync(NetworkStream stream, CancellationToken cancel)
    {
        var answer = new byte[1];
        return await stream.ReadAsync(answer, cancel).ConfigureAwait(false) == 0 ? null : answer[0];
    }

    /// <summary>Tries something until its time is over. Only the caller's own wish to stop is passed on.</summary>
    private static async Task<bool> TryAsync(Func<CancellationToken, ValueTask> step, TimeSpan limit, CancellationToken cancel) =>
        await TryAsync(token => step(token).AsTask(), limit, cancel).ConfigureAwait(false);

    private static async Task<bool> TryAsync(Func<CancellationToken, Task> step, TimeSpan limit, CancellationToken cancel, Action? onLost = null)
    {
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timer.CancelAfter(limit);
        try
        {
            await step(timer.Token).ConfigureAwait(false);
            return true;
        }
        catch (Exception e) when (e is IOException or SocketException)
        {
            onLost?.Invoke();
            return false;
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary>What the printer says about itself.</summary>
    /// <param name="HasAnswered">Whether it answers at all.</param>
    /// <param name="IsLost">Whether the connection is gone.</param>
    /// <param name="Problem">What is wrong, or null.</param>
    private sealed record Condition(bool HasAnswered, bool IsLost, PrinterProblem? Problem);
}
