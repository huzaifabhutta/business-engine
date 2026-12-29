using System.Diagnostics;
using System.Globalization;

namespace App.Updates.Programs;

/// <summary>Keeps the system of this computer running, whatever happens to it.</summary>
/// <param name="programs">Where the versions are.</param>
/// <param name="args">What to say to the system at each start.</param>
/// <param name="times">How long to wait.</param>
/// <param name="log">Gets a line of text when something happens.</param>
public sealed class SiteSupervisor(ProgramFolder programs, IReadOnlyList<string> args, SupervisorTimes times, Action<string> log)
{
    /// <summary>What the system understands as "run without a window, and end when your input ends".</summary>
    public const string UntilInputEnds = "--until-input-ends";

    /// <summary>Runs the system until it is told to stop.</summary>
    /// <param name="stop">Ends it cleanly.</param>
    /// <returns>A task that ends when the system has ended.</returns>
    public async Task RunAsync(CancellationToken stop)
    {
        var pause = times.FirstPause;
        while (!stop.IsCancellationRequested)
        {
            var started = Stopwatch.GetTimestamp();
            await RunOnceAsync(stop).ConfigureAwait(false);
            if (stop.IsCancellationRequested) return;
            if (Stopwatch.GetElapsedTime(started) > times.Healthy) pause = times.FirstPause;
            log(string.Create(CultureInfo.InvariantCulture, $"Next start in {pause.TotalSeconds} s."));
            await Task.Delay(pause, stop).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            pause = pause * 2 < times.LongestPause ? pause * 2 : times.LongestPause;
        }
    }

    private async Task RunOnceAsync(CancellationToken stop)
    {
        try
        {
            var version = programs.Read().Current;
            using var site = SiteProcess.Start(programs.ProgramOf(version), [UntilInputEnds, .. args]);
            log($"Version {version} was started.");
            try
            {
                log($"Version {version} ended with {await site.WaitAsync(stop).ConfigureAwait(false)}.");
            }
            catch (OperationCanceledException)
            {
                log(await site.StopAsync(times.Stop).ConfigureAwait(false) ? "It was stopped." : "It did not end in time and was stopped by force.");
            }
        }
        catch (IOException problem)
        {
            log(problem.Message);
        }
    }
}
