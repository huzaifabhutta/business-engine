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
/// The test database of a live site. It is a second node in the same program, with a folder and an address of its own, so no query can reach
/// both. It knows neither the cloud nor the tax authority. Whatever goes wrong here, selling goes on.
/// </summary>
internal sealed partial class TestDatabase : IAsyncDisposable
{
    private static readonly TimeSpan BetweenTries = TimeSpan.FromSeconds(10);
    private readonly Lock _choice = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly SqliteDatabase _real;
    private readonly DataFolder _folder;
    private readonly SiteNodeOptions _options;
    private readonly ILogger _log;
    private Task _work = Task.CompletedTask;
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private SiteNode? _node;
    private volatile bool _isWanted;
    private volatile Wish? _renewal;
    private volatile bool _hasFailed;
    private volatile Shown? _shown;

    /// <summary>Reads what was chosen before. Nothing is opened before <see cref="Start"/>.</summary>
    /// <param name="real">The database with the real records, which has the present settings.</param>
    /// <param name="folder">The folder of the real one.</param>
    /// <param name="options">How the program was started.</param>
    /// <param name="log">Where to write what went wrong.</param>
    public TestDatabase(SqliteDatabase real, DataFolder folder, SiteNodeOptions options, ILogger<TestDatabase> log) =>
        (_real, _folder, _options, _log, _isWanted) = (real, folder, options, log, folder.IsTestOpen);

    /// <summary>How it is now.</summary>
    public TestDatabaseInfo Info
    {
        get
        {
            var shown = _shown;
            var state = (_isWanted, shown, _renewal, _hasFailed) switch
            {
                (_, _, { }, false) or (false, { }, _, _) => TestDatabaseState.Changing,
                (true, null, _, false) => TestDatabaseState.Changing,
                (true, _, _, true) => TestDatabaseState.Failed,
                (true, _, _, _) => TestDatabaseState.Open,
                _ => TestDatabaseState.Closed,
            };
            return state == TestDatabaseState.Open ? new(state, $"{shown!.Node.Address}".TrimEnd('/')) : new(state, null);
        }
    }

    /// <summary>Where it listens for this computer, or null if it is not open.</summary>
    public int? Port => Info.State == TestDatabaseState.Open ? _shown?.Node.Address.Port : null;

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
    /// <param name="userId">Who wants it.</param>
    public void Save(bool isOpen, Guid userId)
    {
        lock (_choice)
        {
            // It is written down as open once it was made, so that a restart in between never opens an old one.
            if (!isOpen) _folder.IsTestOpen = false;
            _renewal = !isOpen ? null : _isWanted && !_hasFailed ? _renewal : new Wish(userId);
            (_hasFailed, _isWanted) = (false, isOpen);
        }

        Wake();
    }

    /// <summary>Other devices reach both or none.</summary>
    /// <param name="isOn">Whether others may connect.</param>
    public void Share(bool isOn) => _shown?.Node.Sharing.Follow(isOn);

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _work.ConfigureAwait(false);
        await CloseAsync().ConfigureAwait(false);
        _stop.Dispose();
    }

    private void Wake() => Volatile.Read(ref _changed).TrySetResult();

    private async Task RunAsync(int port)
    {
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

            await Task.WhenAny(changed.Task, Task.Delay(_hasFailed ? BetweenTries : Timeout.InfiniteTimeSpan, _stop.Token)).ConfigureAwait(false);
        }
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
            await CloseAsync().ConfigureAwait(false);
            return;
        }

        if (_node is not null) return;
        var node = await SiteNode.StartAsync(_options.ForTests(_folder, port), _stop.Token).ConfigureAwait(false);
        if (node.Damage is { } damage)
        {
            await node.DisposeAsync().ConfigureAwait(false);
            throw new IOException($"The test database is damaged. Open it again to make it anew. {damage}");
        }

        _node = node;
        _shown = new Shown(_node);
        LogOpened(_log, _node.Address);
    }

    private async Task CloseAsync()
    {
        if (_node is not { } node) return;
        (_node, _shown) = (null, null);
        await node.DisposeAsync().ConfigureAwait(false);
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
        if (File.Exists(_folder.Printers)) File.Copy(_folder.Printers, folder.Printers, overwrite: true);
    }

    private sealed record Wish(Guid UserId);

    private sealed record Shown(SiteNode Node);

    [LoggerMessage(Level = LogLevel.Information, Message = "The test database is open at {Address}")]
    private static partial void LogOpened(ILogger log, Uri address);

    [LoggerMessage(Level = LogLevel.Information, Message = "The test database is closed")]
    private static partial void LogClosed(ILogger log);

    [LoggerMessage(Level = LogLevel.Error, Message = "The test database cannot be opened. Selling goes on")]
    private static partial void LogProblem(ILogger log, Exception problem);
}
