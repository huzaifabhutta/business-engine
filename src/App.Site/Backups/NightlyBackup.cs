using Engine.Runtime.Storage;
using Engine.Storage;
using Engine.Storage.Backups;
using Microsoft.Extensions.Logging;

namespace App.Site.Backups;

/// <summary>Makes a backup each night, from the moment the site is set up until the program stops.</summary>
internal sealed partial class NightlyBackup : IAsyncDisposable
{
    /// <summary>The hour, on the clock of the site. By then, also the longest evening is over.</summary>
    private const int Hour = 4;

    private readonly CancellationTokenSource _stop = new();
    private readonly Task _work;

    /// <summary>Starts to wait for the night.</summary>
    /// <param name="database">The database of the site.</param>
    /// <param name="folder">Where the backups are.</param>
    /// <param name="createMaker">Prepares the making of backups. Only called when the first one is needed.</param>
    /// <param name="times">How often to look at the clock.</param>
    /// <param name="time">The clock.</param>
    /// <param name="log">For support.</param>
    public NightlyBackup(SqliteDatabase database, BackupFolder folder, Func<BackupMaker> createMaker, BackupTimes times, TimeProvider time, ILogger<NightlyBackup> log) =>
        _work = Task.Run(() => RunAsync(database, folder, createMaker, times, time, log));

    /// <summary>Why the last try failed, or null if it did not.</summary>
    public string? Problem { get; private set; }

    /// <summary>Whether a backup should be made now. A computer that was off at night makes it when it is started.</summary>
    /// <param name="backups">Those that exist.</param>
    /// <param name="now">The time.</param>
    /// <param name="zone">The time zone of the site.</param>
    /// <returns>True if none was made since the last night.</returns>
    public static bool IsDue(IEnumerable<SiteBackup> backups, DateTimeOffset now, TimeZoneInfo zone)
    {
        var here = TimeZoneInfo.ConvertTime(now, zone).DateTime;
        var night = here.Hour >= Hour ? here.Date.AddHours(Hour) : here.Date.AddDays(-1).AddHours(Hour);

        // One from the future only shows that the clock was wrong.
        return !backups.Any(b => b.MadeAt <= now && TimeZoneInfo.ConvertTime(b.MadeAt, zone).DateTime >= night);
    }

    public async ValueTask DisposeAsync()
    {
        // A node may be stopped twice.
        if (!_stop.IsCancellationRequested) await _stop.CancelAsync().ConfigureAwait(false);
        await _work.ConfigureAwait(false);
        _stop.Dispose();
    }

    private static async Task<TimeZoneInfo?> FindZoneAsync(SqliteDatabase database, CancellationToken cancel)
    {
        if (await database.FindSiteAsync(cancel).ConfigureAwait(false) is not { } site) return null;
        IEngineTransaction transaction = await database.BeginReadAsync(site.BusinessId, site.SiteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
            return (await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false))?.ToBusinessDay().TimeZone;
    }

    private async Task RunAsync(
        SqliteDatabase database, BackupFolder folder, Func<BackupMaker> createMaker, BackupTimes times, TimeProvider time, ILogger log)
    {
        try
        {
            while (true)
            {
                // First a pause, so that the start of the computer is not even slower.
                await Task.Delay(Problem is null ? times.Pause : times.AfterProblem, _stop.Token).ConfigureAwait(false);
                await MakeIfDueAsync(database, folder, createMaker, time, log).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
            // The program stops. A backup that was not finished is made at the next start.
        }
    }

    private async Task MakeIfDueAsync(SqliteDatabase database, BackupFolder folder, Func<BackupMaker> createMaker, TimeProvider time, ILogger log)
    {
        try
        {
            var now = time.GetUtcNow();
            if (await FindZoneAsync(database, _stop.Token).ConfigureAwait(false) is not { } zone || !IsDue(folder.List(), now, zone)) return;
            var backup = await createMaker().MakeAsync(now, _stop.Token).ConfigureAwait(false);
            Problem = null;
            LogMade(log, backup.File);
        }
        catch (Exception problem) when (!_stop.IsCancellationRequested)
        {
            Problem = (problem as BackupException)?.Code ?? "backup.failed";
            LogProblem(log, Problem, problem);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "A backup was made: {File}")]
    private static partial void LogMade(ILogger log, string file);

    [LoggerMessage(Level = LogLevel.Error, Message = "The nightly backup was not made: {Code}")]
    private static partial void LogProblem(ILogger log, string code, Exception problem);
}

/// <summary>How often the program looks whether a backup is due.</summary>
internal sealed record BackupTimes
{
    public TimeSpan Pause { get; init; } = TimeSpan.FromMinutes(1);

    public TimeSpan AfterProblem { get; init; } = TimeSpan.FromHours(1);
}
