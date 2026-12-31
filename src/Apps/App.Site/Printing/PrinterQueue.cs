using System.Collections.Concurrent;
using App.Printing;
using App.Printing.Printers;
using Engine.Contracts.Jobs;
using Microsoft.Extensions.Logging;

namespace App.Site.Printing;

/// <summary>
/// Everything for one printer, one thing after the other. People at the counter come first. Whatever goes wrong here stays here: the
/// sale was saved long before.
/// </summary>
/// <param name="name">What people call the printer.</param>
/// <param name="read">Finds the settings of the printer. They can change at any time.</param>
/// <param name="connect">Makes the connection to the printer.</param>
/// <param name="source">What is to be printed.</param>
/// <param name="nextSettings">Ends when the settings change.</param>
/// <param name="times">How long to wait.</param>
/// <param name="log">Where to write what went wrong.</param>
internal sealed partial class PrinterQueue(
    string name, Func<PrinterSettings> read, Func<LinkedPrinter, IPrinter> connect, Task<PrintSource> source, Func<Task> nextSettings, PrintTimes times, ILogger log)
{
    /// <summary>A printer that fails in the middle each time would otherwise print the same half job all night.</summary>
    private const int MostTries = 3;

    private const int SavingTries = 5;

    private readonly ConcurrentQueue<CounterPrint> _counter = new();
    private readonly Dictionary<Guid, int> _tries = [];
    private readonly HashSet<Guid> _held = [];
    private PrinterSettings? _settings;
    private PrinterProblem? _problem;
    private bool _hasGivenUp;

    /// <summary>What somebody has to do something about, or null.</summary>
    public PrinterProblem? Problem => _problem ?? (_hasGivenUp ? PrinterProblem.Interrupted : null);

    /// <summary>Adds something for a customer.</summary>
    public void Add(CounterPrint print) => _counter.Enqueue(print);

    /// <summary>Prints until it is stopped. While the printer is taken away, there is nothing to do.</summary>
    public async Task RunAsync(CancellationToken stop)
    {
        try
        {
            var prints = await source.WaitAsync(stop).ConfigureAwait(false);
            while (!stop.IsCancellationRequested)
            {
                // Taken before reading, so that nothing in between is missed.
                var change = Task.WhenAny(prints.NextChangeAsync(), nextSettings());
                var settings = read();
                if (!ReferenceEquals(settings, _settings)) StartAgain(settings);
                var step = settings.Printers.FirstOrDefault(p => p.Name == name) is { } printer
                    ? await TryNextAsync(prints, printer, [.. settings.Destinations.Where(d => d.Printer == name)], stop).ConfigureAwait(false) : Step.Nothing;
                if (step == Step.Nothing) await change.WaitAsync(stop).ConfigureAwait(false);
                else if (step == Step.Wait) await Task.Delay(times.Retry, stop).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // What was not sent yet is printed after the next start. What was under way is marked as possibly printed.
        }
    }

    /// <summary>Somebody did something about the printers, so what was given up is worth another try.</summary>
    private void StartAgain(PrinterSettings settings)
    {
        _settings = settings;
        _problem = null;
        TryHeldAgain();
        if (settings.Printers.All(p => p.Name != name)) _counter.Clear();
    }

    private void TryHeldAgain()
    {
        _held.Clear();
        _tries.Clear();
        _hasGivenUp = false;
    }

    private void Hold(Guid jobId)
    {
        _held.Add(jobId);
        _hasGivenUp = true;
    }

    private async Task<Step> TryNextAsync(PrintSource prints, LinkedPrinter printer, IReadOnlyList<DestinationLink> links, CancellationToken stop)
    {
        try
        {
            if (_counter.TryPeek(out var next)) return await PrintAsync(prints, printer, next, stop).ConfigureAwait(false);
            return await prints.FindJobAsync(links, _held, stop).ConfigureAwait(false) is var (job, zone, isTest)
                ? await PrintAsync(prints, printer, job, page => JobPicture.Draw(job, page, zone, isTest), stop).ConfigureAwait(false) : Step.Nothing;
        }
        catch (Exception problem) when (problem is not OperationCanceledException)
        {
            LogFault(problem, name);
            return Step.Wait;
        }
    }

    private async Task<Step> PrintAsync(PrintSource prints, LinkedPrinter printer, CounterPrint print, CancellationToken stop)
    {
        var age = TimeProvider.System.GetElapsedTime(print.AskedAt);
        var opensDrawer = print.OpensDrawer && age < times.Drawer;
        if (age > times.Receipt || (print.Receipt is null && print.Slip is null && !print.IsTest && !opensDrawer)) return Forget();

        IReadOnlyList<DotImage> pages;
        try
        {
            pages = await DrawAsync(prints, printer, print, stop).ConfigureAwait(false);
        }
        catch (Exception problem) when (problem is not OperationCanceledException)
        {
            // It would fail again, and everyone behind it would wait.
            LogFault(problem, name);
            return Forget();
        }

        var result = await SendAsync(printer, pages, opensDrawer, _ => Task.CompletedTask, stop).ConfigureAwait(false);

        // Once something was sent, only a new copy with the mark Duplicate may follow. The person at the counter sees what came out.
        if (result.Outcome == PrintOutcome.NotStarted) return Step.Wait;
        if (print.IsTest && result.Outcome == PrintOutcome.Printed) TryHeldAgain();
        return Forget();

        Step Forget()
        {
            _counter.TryDequeue(out _);
            return Step.GoOn;
        }
    }

    private static async Task<IReadOnlyList<DotImage>> DrawAsync(PrintSource prints, LinkedPrinter printer, CounterPrint print, CancellationToken cancel)
    {
        var paper = FindPaper(printer);
        if (print.Receipt is { } receipt) return ReceiptPicture.Draw(receipt, await prints.ReadLookAsync(receipt.Language, paper, cancel).ConfigureAwait(false));
        if (print.Slip is { } slip) return SlipPicture.Draw(slip, await prints.ReadLookAsync(slip.Language, paper, cancel).ConfigureAwait(false));
        return print.IsTest ? TestPicture.Draw(printer.Name, paper, await prints.ReadTimeAsync(cancel).ConfigureAwait(false)) : [];
    }

    private async Task<Step> PrintAsync(PrintSource prints, LinkedPrinter printer, JobInfo job, Func<PaperSize, IReadOnlyList<DotImage>> draw, CancellationToken stop)
    {
        IReadOnlyList<DotImage> pages;
        try
        {
            pages = draw(FindPaper(printer));
        }
        catch (Exception problem)
        {
            LogFault(problem, name);
            Hold(job.JobId);
            return Step.GoOn;
        }

        // Saved before the first byte goes out. If the power fails now, the next copy still says that it may be the second one.
        var result = await SendAsync(
            printer, pages, false, cancel => job.State == JobState.Waiting ? prints.SaveAsync(job.JobId, JobState.MayHavePrinted, cancel) : Task.CompletedTask, stop)
            .ConfigureAwait(false);
        switch (result.Outcome)
        {
            case PrintOutcome.NotStarted:
                return Step.Wait;
            case PrintOutcome.Printed:
                await SavePrintedAsync(prints, job.JobId).ConfigureAwait(false);
                _tries.Remove(job.JobId);
                return Step.GoOn;
            default:
                if ((_tries[job.JobId] = _tries.GetValueOrDefault(job.JobId) + 1) >= MostTries) Hold(job.JobId);
                return Step.Wait;
        }
    }

    /// <summary>A print that has begun may still end after the program was asked to stop, but not for long.</summary>
    private async Task<PrintResult> SendAsync(
        LinkedPrinter printer, IReadOnlyList<DotImage> pages, bool opensDrawer, Func<CancellationToken, Task> beforeStart, CancellationToken stop)
    {
        using var limit = new CancellationTokenSource();
        var hasStarted = false;
        using var stopping = stop.Register(() => limit.CancelAfter(hasStarted ? times.Stop : TimeSpan.Zero));
        var result = await connect(printer).PrintAsync(
            pages, opensDrawer,
            async cancel =>
            {
                hasStarted = true;
                stop.ThrowIfCancellationRequested();
                await beforeStart(cancel).ConfigureAwait(false);
            },
            limit.Token).ConfigureAwait(false);
        if (result.Problem != _problem && result.Problem is { } problem) LogProblem(name, problem);
        _problem = result.Problem;
        return result;
    }

    private async Task SavePrintedAsync(PrintSource prints, Guid jobId)
    {
        for (var i = 1; ; i++)
        {
            try
            {
                await prints.SaveAsync(jobId, JobState.Printed, CancellationToken.None).ConfigureAwait(false);
                return;
            }
            catch (Exception problem) when (i < SavingTries)
            {
                LogFault(problem, name);
                await Task.Delay(TimeSpan.FromSeconds(1), CancellationToken.None).ConfigureAwait(false);
            }
        }
    }

    private static PaperSize FindPaper(LinkedPrinter printer) => PaperSize.All.FirstOrDefault(p => p.Name == printer.Paper) ?? PaperSize.Wide;

    [LoggerMessage(Level = LogLevel.Warning, Message = "The printer {Printer} needs help: {Problem}")]
    private partial void LogProblem(string printer, PrinterProblem problem);

    [LoggerMessage(Level = LogLevel.Error, Message = "Something could not be printed at {Printer}")]
    private partial void LogFault(Exception fault, string printer);

    /// <summary>What to do after a try.</summary>
    private enum Step
    {
        /// <summary>There was nothing to print.</summary>
        Nothing,

        /// <summary>The printer needs help first.</summary>
        Wait,

        /// <summary>Look for the next one.</summary>
        GoOn,
    }
}
