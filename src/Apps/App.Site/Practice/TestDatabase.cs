using System.Diagnostics;
using System.Security.Cryptography;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Modules;
using Engine.Runtime.Settings;
using Engine.Storage;
using Engine.Storage.Sync;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace App.Site.Practice;

/// <summary>
/// The test database of a live site. It is open in a program of its own, with a folder and an address of its own, so no query can reach both,
/// and a crash there stops no sale. It knows neither the cloud nor the tax authority. Whatever goes wrong with it, selling goes on.
/// </summary>
internal sealed partial class TestDatabase : IAsyncDisposable
{
    private readonly Lock _choice = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly SqliteDatabase _real;
    private readonly DataFolder _folder;
    private readonly SiteNodeOptions _options;
    private readonly ILogger _log;
    private Task _work = Task.CompletedTask;
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile IReadOnlyList<string> _networks = [];
    private volatile SandboxServer? _server;
    private volatile bool _isWanted;
    private volatile bool _prints;
    private volatile Wish? _renewal;
    private volatile bool _hasFailed;

    /// <summary>Reads what was chosen before. Nothing is opened before <see cref="Start"/>.</summary>
    /// <param name="real">The database with the real records, which has the present settings.</param>
    /// <param name="folder">The folder of the real one.</param>
    /// <param name="options">How the program was started.</param>
    /// <param name="log">Where to write what went wrong.</param>
    public TestDatabase(SqliteDatabase real, DataFolder folder, SiteNodeOptions options, ILogger<TestDatabase> log) =>
        (_real, _folder, _options, _log, _isWanted, _prints) = (real, folder, options, log, folder.IsTestOpen, folder.TestPrints);

    /// <summary>How it is now.</summary>
    public TestDatabaseInfo Info
    {
        get
        {
            var server = _server;
            var state = (_isWanted, server, _renewal, _hasFailed) switch
            {
                (_, _, { }, false) or (false, { }, _, _) => TestDatabaseState.Changing,
                (true, null, _, false) => TestDatabaseState.Changing,
                (true, _, _, true) => TestDatabaseState.Failed,
                (true, _, _, _) => TestDatabaseState.Open,
                _ => TestDatabaseState.Closed,
            };
            return state == TestDatabaseState.Open ? new(state, $"{server!.Address}".TrimEnd('/'), _prints) : new(state, null, false);
        }
    }

    /// <summary>Where it listens for this computer, or null if it is not open.</summary>
    public int? Port => Info.State == TestDatabaseState.Open ? _server?.Address.Port : null;

    /// <summary>The number of its program, or null if none runs.</summary>
    internal int? ProcessId => _server?.ProcessId;

    /// <summary>Before a site is live, its only database is the one for testing.</summary>
    /// <param name="moment">The site.</param>
    /// <exception cref="RefusedException">It is not live yet.</exception>
    public static void CheckLive(SiteMoment moment)
    {
        if (moment.Settings.Mode == OperatingMode.Test)
            throw new RefusedException("testing.only", "This site is still testing, so this is the test database already.");
    }

    /// <summary>Opens it if it was open before, and then follows what people choose.</summary>
    /// <param name="port">Where the real one listens for this computer.</param>
    public void Start(int port) => _work = Task.Run(() => RunAsync(port));

    /// <summary>Changes the choice. A moment later, it is open or closed.</summary>
    /// <param name="isOpen">Whether people may work with it. If it was closed or damaged, it is made again from the present settings.</param>
    /// <param name="prints">Whether it may use the printers.</param>
    /// <param name="userId">Who wants it.</param>
    public void Save(bool isOpen, bool prints, Guid userId)
    {
        lock (_choice)
        {
            // It is written down as open once it was made, so that a restart in between never opens an old one.
            if (!isOpen) _folder.IsTestOpen = false;
            _folder.TestPrints = _prints = isOpen && prints;
            _renewal = !isOpen ? null : _isWanted && !_hasFailed ? _renewal : new Wish(userId);
            (_hasFailed, _isWanted) = (false, isOpen);
        }

        if (isOpen) TellPrinting(_server);
        Volatile.Read(ref _changed).TrySetResult();
    }

    /// <summary>Other devices reach both at the same addresses, or none.</summary>
    /// <param name="networks">Where others may connect now.</param>
    public void Share(IReadOnlyList<string> networks)
    {
        _networks = networks;
        _server?.Share(networks);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _work.ConfigureAwait(false);
        await CloseAsync().ConfigureAwait(false);
        _stop.Dispose();
    }

    private void TellPrinting(SandboxServer? server) => server?.Say(_prints ? SandboxLines.Print : SandboxLines.PrintNothing);

    private async Task RunAsync(int port)
    {
        var pause = _options.SandboxTimes.FirstPause;
        while (!_stop.IsCancellationRequested)
        {
            // Taken before looking, so that no change in between is missed.
            var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Volatile.Write(ref _changed, changed);
            try
            {
                await FollowAsync(port).ConfigureAwait(false);
                _hasFailed = false;
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested)
            {
                return;
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or CryptographicException or SqliteException or InvalidOperationException)
            {
                _hasFailed = true;
                LogProblem(_log, problem);
            }

            var started = Stopwatch.GetTimestamp();
            if (await WatchAsync(changed.Task).ConfigureAwait(false) is { } reason)
            {
                _hasFailed = true;
                LogCrash(_log, reason);
                await CloseAsync().ConfigureAwait(false);
            }

            if (!_hasFailed || Stopwatch.GetElapsedTime(started) > _options.SandboxTimes.LongestPause) pause = _options.SandboxTimes.FirstPause;
            if (!_hasFailed) continue;
            await Task.WhenAny(changed.Task, Task.Delay(pause, _stop.Token)).ConfigureAwait(false);
            pause = pause * 2 < _options.SandboxTimes.LongestPause ? pause * 2 : _options.SandboxTimes.LongestPause;
        }
    }

    /// <summary>Waits until somebody chooses something else.</summary>
    /// <returns>What happened if its program broke down before that, or null.</returns>
    private async Task<string?> WatchAsync(Task changed)
    {
        if (_hasFailed) return null;
        using var watching = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        var broken = _server?.WatchAsync(watching.Token);
        await Task.WhenAny(changed, broken ?? Task.Delay(Timeout.Infinite, watching.Token)).ConfigureAwait(false);
        if (broken is { IsCompletedSuccessfully: true } && !changed.IsCompleted) return await broken.ConfigureAwait(false);
        await watching.CancelAsync().ConfigureAwait(false);
        if (broken is not null) await ((Task)broken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        return null;
    }

    private async Task FollowAsync(int port)
    {
        // Someone may have taken its folder away while the program was off.
        if ((_renewal ?? (_isWanted && !DataFolder.HasSite(_folder.Test) ? new Wish(Guid.Empty) : null)) is { } wish)
        {
            await CloseAsync().ConfigureAwait(false);
            await MakeAsync(wish.UserId).ConfigureAwait(false);
            lock (_choice)
            {
                // Somebody may have closed it meanwhile.
                if (ReferenceEquals(_renewal, wish)) (_renewal, _folder.IsTestOpen) = (null, true);
            }
        }

        if (!_isWanted)
        {
            await SendAwayAsync().ConfigureAwait(false);
            await CloseAsync().ConfigureAwait(false);
            return;
        }

        if (_server is not null) return;
        var networks = _networks;
        var server = await SandboxServer.StartAsync(_options, port, networks, _stop.Token).ConfigureAwait(false);
        TellPrinting(server);
        _server = server;

        // Only now, so that a change in between reaches it in any case.
        if (!ReferenceEquals(networks, _networks)) server.Share(_networks);
        LogOpened(_log, server.Address);
    }

    /// <summary>Whoever is still in it goes back to real sales before it closes.</summary>
    private async Task SendAwayAsync()
    {
        if (_server is not { } server) return;
        server.Say(SandboxLines.Closing);
        await Task.Delay(_options.SandboxTimes.Notice, _stop.Token).ConfigureAwait(false);
    }

    private async Task CloseAsync()
    {
        if (_server is not { } server) return;
        if (!await server.StopAsync().ConfigureAwait(false)) LogForce(_log);
        _server = null;
        server.Dispose();
        LogClosed(_log);
    }

    /// <summary>Copies the present settings into an empty database, and then puts it in the place of the old one.</summary>
    private async Task MakeAsync(Guid userId)
    {
        using var folder = DataFolder.Open(_folder.Test, _options.Protection);
        using var candidate = folder.CreateCandidate();
        var (ids, now) = (new SystemIdSource(_options.Time), _options.Time.GetUtcNow());
        var nodeId = ids.Create();
        var test = new SqliteDatabase(candidate.Source, nodeId, _options.Time, ids);
        await test.PrepareAsync(new ModuleHost(_options.Modules).Structures, _stop.Token).ConfigureAwait(false);
        await SettingsCopy.CopyAsync(_real, test, TaxSubmission.ForTestsAlone, userId, now, _stop.Token).ConfigureAwait(false);
        await test.FinishFileAsync(_stop.Token).ConfigureAwait(false);
        folder.Replace(candidate, nodeId, now);
    }

    private sealed record Wish(Guid UserId);

    [LoggerMessage(Level = LogLevel.Information, Message = "The test database is open at {Address}")]
    private static partial void LogOpened(ILogger log, Uri address);

    [LoggerMessage(Level = LogLevel.Information, Message = "The test database is closed")]
    private static partial void LogClosed(ILogger log);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The test database did not end in time and was stopped by force")]
    private static partial void LogForce(ILogger log);

    [LoggerMessage(Level = LogLevel.Error, Message = "The test database cannot be opened. Selling goes on")]
    private static partial void LogProblem(ILogger log, Exception problem);

    [LoggerMessage(Level = LogLevel.Error, Message = "The test database broke down and is opened again soon. Selling goes on. {Reason}")]
    private static partial void LogCrash(ILogger log, string reason);
}
