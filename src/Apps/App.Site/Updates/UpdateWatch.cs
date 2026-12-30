using App.Site.Backups;
using App.Updates.Exchange;
using App.Updates.Packages;
using Engine.Storage;
using Microsoft.Extensions.Logging;

namespace App.Site.Updates;

/// <summary>Waits with a downloaded update until nobody works, and makes a backup. The launcher does the rest, because this program has to end for it.</summary>
internal sealed partial class UpdateWatch : IAsyncDisposable
{
    /// <summary>For the backup, for the copy of the records, for a changed structure, and for the unpacked program.</summary>
    private const int Room = 4;

    private readonly CancellationTokenSource _stop = new();
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly UpdateFolder _updates;
    private readonly SqliteDatabase _database;
    private readonly NightlyBackup _backup;
    private readonly SiteNodeOptions _options;
    private readonly ILogger _log;
    private readonly DateTimeOffset _startedAt;
    private readonly Task _work;

    /// <summary>Starts to wait.</summary>
    /// <param name="updates">Where a downloaded update is.</param>
    /// <param name="database">The database of the site.</param>
    /// <param name="backup">Makes the backup.</param>
    /// <param name="options">The clock and the disk.</param>
    /// <param name="log">For support.</param>
    public UpdateWatch(UpdateFolder updates, SqliteDatabase database, NightlyBackup backup, SiteNodeOptions options, ILogger<UpdateWatch> log)
    {
        (_updates, _database, _backup, _options, _log, _startedAt) = (updates, database, backup, options, log, options.Time.GetUtcNow());
        _work = Task.Run(RunAsync);
    }

    /// <summary>Ends when the launcher should install the update now.</summary>
    public Task Ready => _ready.Task;

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _work.ConfigureAwait(false);
        _stop.Dispose();
    }

    private async Task RunAsync()
    {
        try
        {
            while (true)
            {
                if (await PrepareAsync().ConfigureAwait(false) is not { } pause) break;
                await Task.Delay(pause, _stop.Token).ConfigureAwait(false);
            }

            LogReady(_log);
            _ready.SetResult();
        }
        catch (Exception) when (_stop.IsCancellationRequested)
        {
            // The program stops. It looks again at the next start.
            // Something else can go wrong in the same moment, and must not keep the rest from stopping.
        }
    }

    /// <summary>Gets everything ready for an update, if there is one and nobody works.</summary>
    /// <returns>How long to wait before the next look, or null if the launcher can begin.</returns>
    private async Task<TimeSpan?> PrepareAsync()
    {
        var times = _options.UpdateTimes;
        try
        {
            if (_updates.Find() is not { } update || await FindLastEntryAsync().ConfigureAwait(false) is not { } last) return times.Pause;
            if (!HasRoom(update.File))
            {
                LogNoRoom(_log);
                return times.AfterProblem;
            }

            if (!await _backup.MakeAfterAsync(last, _stop.Token).ConfigureAwait(false)) return times.AfterProblem;

            // The backup took a while, and somebody may have begun to work.
            return await FindLastEntryAsync().ConfigureAwait(false) == last ? null : times.Pause;
        }
        catch (Exception problem) when (!_stop.IsCancellationRequested)
        {
            // Nothing can be done with it, so that it can be downloaded again.
            if (problem is PackageException) _updates.Clear();
            LogProblem(_log, problem);
            return times.AfterProblem;
        }
    }

    /// <summary>When somebody last changed something, or null if this is no time for an update.</summary>
    private async Task<DateTimeOffset?> FindLastEntryAsync()
    {
        if (await _database.FindSiteAsync(_stop.Token).ConfigureAwait(false) is not { } site) return null;
        var last = await _database.FindLastEntryTimeAsync(_stop.Token).ConfigureAwait(false);
        var transaction = await _database.BeginReadAsync(site.BusinessId, site.SiteId, _stop.Token).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            if (await transaction.Settings.FindLatestAsync(_stop.Token).ConfigureAwait(false) is not { } settings) return null;
            var open = await transaction.Orders.ReadOpenAsync(_stop.Token).ConfigureAwait(false);
            return QuietTime.IsNow(_options.Time.GetUtcNow(), settings.ToBusinessDay().TimeZone, _startedAt, last, open.Count) ? last : null;
        }
    }

    private bool HasRoom(string file)
    {
        var database = Path.Combine(_options.DataFolder, "site.db");
        var size = new[] { database, $"{database}-wal", file }.Where(File.Exists).Sum(f => new FileInfo(f).Length);
        return _options.ReadFreeSpace(database) is not { } free || free >= Room * size;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "The program ends now, so that an update can be installed.")]
    private static partial void LogReady(ILogger log);

    [LoggerMessage(Level = LogLevel.Warning, Message = "There is not enough free space for an update.")]
    private static partial void LogNoRoom(ILogger log);

    [LoggerMessage(Level = LogLevel.Error, Message = "The update cannot be installed now.")]
    private static partial void LogProblem(ILogger log, Exception problem);
}
