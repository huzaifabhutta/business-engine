namespace App.Printing.Printers;

/// <summary>A receipt printer without a network address, which this computer knows by a name.</summary>
/// <param name="spooler">The queues of this computer.</param>
/// <param name="name">What this computer calls the printer.</param>
/// <param name="patience">How long to wait.</param>
public sealed class SpooledPrinter(ISpooler spooler, string name, PrinterPatience patience) : IPrinter
{
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(100);

    /// <inheritdoc/>
    public async Task<PrintResult> PrintAsync(
        IReadOnlyList<DotImage> pages, bool opensDrawer, Func<CancellationToken, Task> beforeStart, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(beforeStart);

        // The queue takes everything, also for a printer that is off. Hours later, all of it would come out at once.
        if (await Task.Run(() => spooler.FindProblem(name), cancel).ConfigureAwait(false) is { } problem) return new PrintResult(PrintOutcome.NotStarted, problem);
        await beforeStart(cancel).ConfigureAwait(false);

        int entry;
        try
        {
            byte[] bytes = [.. PrinterCode.PrintAll(pages, opensDrawer).SelectMany(p => p.ToArray())];
            entry = await Task.Run(() => spooler.Add(name, bytes), cancel).ConfigureAwait(false);
        }
        catch (IOException)
        {
            return new PrintResult(PrintOutcome.NotStarted, PrinterProblem.Off);
        }

        SpoolerProgress progress;
        try
        {
            progress = await WaitAsync(entry, cancel).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            await Task.Run(() => spooler.TakeBack(name, entry), CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        if (progress.IsDone) return new PrintResult(PrintOutcome.Printed, null);
        var hasNothing = await Task.Run(() => spooler.TakeBack(name, entry), CancellationToken.None).ConfigureAwait(false);
        return hasNothing ? new PrintResult(PrintOutcome.NotStarted, progress.Problem ?? PrinterProblem.Off)
            : new PrintResult(PrintOutcome.MayHavePrinted, progress.Problem ?? PrinterProblem.Interrupted);
    }

    private async Task<SpoolerProgress> WaitAsync(int entry, CancellationToken cancel)
    {
        var start = TimeProvider.System.GetTimestamp();
        while (true)
        {
            var progress = await Task.Run(() => spooler.Look(name, entry), cancel).ConfigureAwait(false);
            if (progress.IsDone || TimeProvider.System.GetElapsedTime(start) >= patience.Print) return progress;
            await Task.Delay(Pause, cancel).ConfigureAwait(false);
        }
    }
}
