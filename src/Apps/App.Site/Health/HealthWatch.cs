using System.Reflection;
using Engine.Core.Health;
using Engine.Storage;
using Engine.Storage.Backups;
using Microsoft.Extensions.Logging;

namespace App.Site.Health;

/// <summary>Looks at the computer again and again, and writes down what it sees. The screens and support read it from there.</summary>
internal sealed partial class HealthWatch : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _work;

    /// <summary>Starts to look.</summary>
    /// <param name="database">The database of the site.</param>
    /// <param name="look">Looks at the computer once.</param>
    /// <param name="times">How often to look and to write.</param>
    /// <param name="time">The clock.</param>
    /// <param name="log">For support.</param>
    public HealthWatch(SqliteDatabase database, Func<ComputerCondition> look, HealthTimes times, TimeProvider time, ILogger<HealthWatch> log) =>
        _work = Task.Run(() => RunAsync(database, look, times, time, log));

    /// <summary>The version of this program, with the beginning of the commit that it was made from.</summary>
    public static string ProgramVersion { get; } = Shorten(typeof(HealthWatch).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion);

    /// <summary>Looks at the computer.</summary>
    /// <param name="database">The file of the database.</param>
    /// <param name="readFreeSpace">Reads how much room is on its disk.</param>
    /// <param name="backups">Where the backups are.</param>
    /// <param name="backupProblem">Why the last backup failed.</param>
    /// <param name="errors">How many errors there were.</param>
    /// <param name="now">The time.</param>
    /// <returns>What it sees.</returns>
    public static ComputerCondition Look(
        string database, Func<string, long?> readFreeSpace, BackupFolder backups, string? backupProblem, int errors, DateTimeOffset now) =>
        new(ProgramVersion, readFreeSpace(database), backups.List().FirstOrDefault(b => b.MadeAt <= now)?.MadeAt, backupProblem, errors);

    /// <summary>Whether something changed that someone wants to know at once. Free space always changes a little.</summary>
    public static bool IsNews(ComputerCondition before, ComputerCondition now) =>
        before with { FreeBytes = null } != now with { FreeBytes = null } || before.FreeBytes < SiteCondition.LowDiskSpace != now.FreeBytes < SiteCondition.LowDiskSpace;

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _work.ConfigureAwait(false);
        _stop.Dispose();
    }

    private static string Shorten(string version) => version.Split('+') is [var number, { Length: > 7 } commit] ? $"{number}+{commit[..7]}" : version;

    private async Task RunAsync(SqliteDatabase database, Func<ComputerCondition> look, HealthTimes times, TimeProvider time, ILogger log)
    {
        (ComputerCondition Computer, DateTimeOffset At)? noted = null;
        try
        {
            while (true)
            {
                try
                {
                    var (computer, now) = (look(), time.GetUtcNow());
                    if ((noted is not { } last || IsNews(last.Computer, computer) || now - last.At >= times.Longest)
                        && await database.FindSiteAsync(_stop.Token).ConfigureAwait(false) is { } site)
                    {
                        await database.NoteComputerAsync(site.BusinessId, site.SiteId, computer, _stop.Token).ConfigureAwait(false);
                        noted = (computer, now);
                    }
                }
                catch (Exception problem) when (!_stop.IsCancellationRequested)
                {
                    LogProblem(log, problem);
                }

                await Task.Delay(times.Pause, _stop.Token).ConfigureAwait(false);
            }
        }
        catch (Exception) when (_stop.IsCancellationRequested)
        {
            // The program stops.
            // Something else can go wrong in the same moment, and must not keep the rest from stopping.
        }
    }

    // A warning and no error, or the errors that are counted would never end.
    [LoggerMessage(Level = LogLevel.Warning, Message = "The condition of this computer could not be written down")]
    private static partial void LogProblem(ILogger log, Exception problem);
}

/// <summary>How often the program looks at its computer.</summary>
internal sealed record HealthTimes
{
    public TimeSpan Pause { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>After this time it is written down also if nothing changed, so that support sees that the site is alive.</summary>
    public TimeSpan Longest { get; init; } = TimeSpan.FromHours(1);
}
