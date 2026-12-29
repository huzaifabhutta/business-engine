using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Logging;

namespace App.Site.Sharing;

/// <summary>
/// Lets other devices in the building connect while it is switched on. The main computer keeps an address of its own that is never
/// touched, so work at the counter goes on whatever happens here.
/// </summary>
internal sealed partial class SiteSharing : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly Dictionary<string, WebApplication> _doors = new(StringComparer.Ordinal);
    private readonly DataFolder _folder;
    private readonly SiteNodeOptions _options;
    private readonly ILogger _log;
    private readonly bool _canChange;
    private Task _work = Task.CompletedTask;
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Uri? _own;
    private volatile bool _isOn;
    private volatile string? _address;

    /// <summary>Reads what was chosen before. Nothing is opened before <see cref="Start"/>.</summary>
    /// <param name="folder">Remembers the choice.</param>
    /// <param name="options">How the program was started.</param>
    /// <param name="log">Where to write what went wrong.</param>
    public SiteSharing(DataFolder folder, SiteNodeOptions options, ILogger<SiteSharing> log)
    {
        (_folder, _options, _log) = (folder, options, log);
        _canChange = options.IsOnlyForThisComputer;
        _isOn = folder.IsShared;
    }

    /// <summary>How it is now.</summary>
    public SharingInfo Info => _canChange
        ? new SharingInfo(_isOn, true, _isOn ? _address : null)
        : new SharingInfo(true, false, _own is null ? null : NetworkAddress.Find(_own, _options.ReadNetworks() is [var first, ..] ? first : null));

    /// <summary>Begins to follow the choice, and the addresses that the router gives to this computer.</summary>
    /// <param name="own">Where the program already listens.</param>
    /// <param name="open">Creates the pages and the API for one more address. It is not started yet.</param>
    public void Start(Uri own, Func<string, WebApplication> open)
    {
        _own = own;
        if (_canChange) _work = Task.Run(() => RunAsync(own.Port, open));
    }

    /// <summary>Changes the choice. A moment later, the addresses are open or closed.</summary>
    /// <param name="isOn">Whether others may connect.</param>
    public void Save(bool isOn)
    {
        _folder.IsShared = isOn;
        _isOn = isOn;
        Volatile.Read(ref _changed).TrySetResult();
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        // A node may be stopped twice.
        if (!_stop.IsCancellationRequested) await _stop.CancelAsync().ConfigureAwait(false);
        await _work.ConfigureAwait(false);
        _stop.Dispose();
    }

    private async Task RunAsync(int port, Func<string, WebApplication> open)
    {
        while (!_stop.IsCancellationRequested)
        {
            // Taken before looking, so that no change in between is missed.
            var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Volatile.Write(ref _changed, changed);
            await FollowAsync(_isOn ? [.. _options.ReadNetworks().Select(n => $"http://{n}:{port}")] : [], open).ConfigureAwait(false);
            await Task.WhenAny(changed.Task, Task.Delay(_options.SharingPause, _stop.Token)).ConfigureAwait(false);
        }

        await FollowAsync([], open).ConfigureAwait(false);
    }

    /// <summary>Opens exactly these addresses. What is already open stays as it is.</summary>
    private async Task FollowAsync(string[] wanted, Func<string, WebApplication> open)
    {
        foreach (var address in _doors.Keys.Except(wanted).ToArray())
        {
            _doors.Remove(address, out var door);
            await CloseAsync(door!).ConfigureAwait(false);
            LogClosed(_log, address);
        }

        foreach (var address in wanted.Except(_doors.Keys).ToArray())
        {
            var door = open(address);
            try
            {
                await door.StartAsync(_stop.Token).ConfigureAwait(false);
                _doors.Add(address, door);
                LogOpened(_log, address);
            }
            catch (Exception problem) when (problem is IOException or OperationCanceledException or System.Net.Sockets.SocketException)
            {
                // It is tried again after the pause. The counter works all the same.
                await door.DisposeAsync().ConfigureAwait(false);
                LogProblem(_log, address, problem.Message);
            }
        }

        _address = wanted.FirstOrDefault(_doors.ContainsKey);
    }

    private static async Task CloseAsync(WebApplication door)
    {
        await door.StopAsync().ConfigureAwait(false);
        await door.DisposeAsync().ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Other devices can connect at {Address}")]
    private static partial void LogOpened(ILogger log, string address);

    [LoggerMessage(Level = LogLevel.Information, Message = "Other devices cannot connect at {Address} any more")]
    private static partial void LogClosed(ILogger log, string address);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Other devices cannot connect at {Address}: {Reason}")]
    private static partial void LogProblem(ILogger log, string address, string reason);
}
