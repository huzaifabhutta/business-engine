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
    private readonly SemaphoreSlim _onlyOne = new(1);
    private readonly SqliteDatabase _database;
    private readonly BackupFolder _folder;
    private readonly Func<BackupMaker> _createMaker;
    private readonly TimeProvider _time;
    private readonly ILogger _log;
    private readonly BackupWish _wish;
    private readonly Task _work;

    /// <summary>Starts to wait for the night.</summary>
    /// <param name="database">The database of the site.</param>
    /// <param name="folder">Where the backups are.</param>
    /// <param name="createMaker">Prepares the making of backups. Only called when the first one is needed.</param>
    /// <param name="times">How often to look at the clock.</param>
    /// <param name="time">The clock.</param>
    /// <param name="log">For support.</param>
    /// <param name="wish">Tells when somebody does not want to wait for the night.</param>
    public NightlyBackup(SqliteDatabase database, BackupFolder folder, Func<BackupMaker> createMaker, BackupTimes times, TimeProvider time, ILogger<NightlyBackup> log, BackupWish wish)
    {
        (_database, _folder, _createMaker, _time, _log, _wish) = (database, folder, createMaker, time, log, wish);
        _work = Task.Run(() => RunAsync(times));
    }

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

    /// <summary>Makes sure that there is a backup with everything up to a moment.</summary>
    /// <param name="moment">The moment.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>Whether there is one.</returns>
    public Task<bool> MakeAfterAsync(DateTimeOffset moment, CancellationToken cancel) =>
        MakeAsync((backups, now) => Task.FromResult(!backups.Any(b => b.MadeAt > moment && b.MadeAt <= now)), cancel);

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _work.ConfigureAwait(false);
        _stop.Dispose();
        _onlyOne.Dispose();
    }

    private async Task<TimeZoneInfo?> FindZoneAsync(CancellationToken cancel)
    {
        if (await _database.FindSiteAsync(cancel).ConfigureAwait(false) is not { } site) return null;
        IEngineTransaction transaction = await _database.BeginReadAsync(site.BusinessId, site.SiteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
            return (await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false))?.ToBusinessDay().TimeZone;
    }

    private async Task RunAsync(BackupTimes times)
    {
        try
        {
            while (true)
            {
                // First a pause, so that the start of the computer is not even slower.
                if (await _wish.WaitAsync(Problem is null ? times.Pause : times.AfterProblem, _stop.Token).ConfigureAwait(false))
                {
                    // The names of the files know no less than a second.
                    await MakeAfterAsync(_time.GetUtcNow().AddSeconds(-1), _stop.Token).ConfigureAwait(false);
                    continue;
                }

                await MakeAsync(async (backups, now) => await FindZoneAsync(_stop.Token).ConfigureAwait(false) is { } zone && IsDue(backups, now, zone), _stop.Token).ConfigureAwait(false);
            }
        }
        catch (Exception) when (_stop.IsCancellationRequested)
        {
            // The program stops. A backup that was not finished is made at the next start.
            // Something else can go wrong in the same moment, and must not keep the rest from stopping.
        }
    }

    /// <summary>Makes a backup if it is needed.</summary>
    /// <returns>False if that was not possible.</returns>
    private async Task<bool> MakeAsync(Func<IReadOnlyList<SiteBackup>, DateTimeOffset, Task<bool>> isNeeded, CancellationToken cancel)
    {
        await _onlyOne.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            var now = _time.GetUtcNow();
            if (!await isNeeded(_folder.List(), now).ConfigureAwait(false)) return true;
            var backup = await _createMaker().MakeAsync(now, cancel).ConfigureAwait(false);
            Problem = null;
            LogMade(_log, backup.File);
            return true;
        }
        catch (Exception problem) when (!cancel.IsCancellationRequested)
        {
            Problem = (problem as BackupException)?.Code ?? "backup.failed";
            LogProblem(_log, Problem, problem);
            return false;
        }
        finally
        {
            _onlyOne.Release();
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
