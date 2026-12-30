using System.Security.Cryptography;
using App.Site.Sharing.Encryption;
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
    private readonly Dictionary<SharedAddress, WebApplication[]> _doors = [];
    private readonly DataFolder _folder;
    private readonly SiteNodeOptions _options;
    private readonly ILogger _log;
    private readonly bool _canChange;
    private SiteAuthority? _authority;
    private Task _work = Task.CompletedTask;
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile bool _isOn;
    private volatile Shown? _shown;

    /// <summary>Reads what was chosen before. Nothing is opened before <see cref="StartAsync"/>.</summary>
    /// <param name="folder">Remembers the choice.</param>
    /// <param name="options">How the program was started.</param>
    /// <param name="log">Where to write what went wrong.</param>
    public SiteSharing(DataFolder folder, SiteNodeOptions options, ILogger<SiteSharing> log)
    {
        (_folder, _options, _log) = (folder, options, log);

        // The test database is shared together with the real one.
        _canChange = options.IsOnlyForThisComputer && options.Real is null;
        _isOn = !options.IsOnlyForThisComputer || (options.Real ?? folder).IsShared;
    }

    /// <summary>How it is now.</summary>
    public SharingInfo Info
    {
        get
        {
            var (isOn, shown) = (_isOn, _shown);
            return isOn ? new SharingInfo(true, _canChange, shown?.Address, shown?.Fingerprint) : new SharingInfo(false, _canChange, null, null);
        }
    }

    /// <summary>Opens what was chosen, and then follows the choice and the addresses that the router gives to this computer.</summary>
    /// <param name="port">Where the program already listens for this computer.</param>
    /// <param name="create">Creates the two doors of one more address: the open one and the encrypted one. They are not started yet.</param>
    public async Task StartAsync(int port, Func<SharedAddress, SiteAuthority, WebApplication[]> create)
    {
        await FollowAsync(port, create).ConfigureAwait(false);
        _work = Task.Run(() => RunAsync(port, create));
    }

    /// <summary>Changes the choice. A moment later, the addresses are open or closed.</summary>
    /// <param name="isOn">Whether others may connect.</param>
    public void Save(bool isOn)
    {
        _folder.IsShared = isOn;
        Follow(isOn);
    }

    /// <summary>Opens or closes the addresses without writing it down.</summary>
    /// <param name="isOn">Whether others may connect.</param>
    public void Follow(bool isOn)
    {
        _isOn = isOn;
        Volatile.Read(ref _changed).TrySetResult();
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _work.ConfigureAwait(false);
        await FollowAsync([], (_, _) => []).ConfigureAwait(false);
        _authority?.Dispose();
        _stop.Dispose();
    }

    private async Task RunAsync(int port, Func<SharedAddress, SiteAuthority, WebApplication[]> create)
    {
        while (!_stop.IsCancellationRequested)
        {
            // Taken before looking, so that no change in between is missed.
            var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Volatile.Write(ref _changed, changed);
            await FollowAsync(port, create).ConfigureAwait(false);
            await Task.WhenAny(changed.Task, Task.Delay(_options.SharingPause, _stop.Token)).ConfigureAwait(false);
        }
    }

    private Task FollowAsync(int port, Func<SharedAddress, SiteAuthority, WebApplication[]> create) =>
        FollowAsync(_isOn ? [.. _options.ReadNetworks().Where(_options.MayShare).Select(n => new SharedAddress(n, port))] : [], create);

    /// <summary>Opens exactly these addresses. What is already open stays as it is.</summary>
    private async Task FollowAsync(SharedAddress[] wanted, Func<SharedAddress, SiteAuthority, WebApplication[]> create)
    {
        foreach (var address in _doors.Keys.Except(wanted).ToArray())
        {
            _doors.Remove(address, out var doors);
            await CloseAsync(doors!).ConfigureAwait(false);
            LogClosed(_log, address.Open);
        }

        foreach (var address in wanted.Except(_doors.Keys).ToArray())
        {
            WebApplication[] doors = [];
            try
            {
                doors = create(address, _authority ??= (_options.Real ?? _folder).ReadAuthority(_options.Time.GetUtcNow()));
                foreach (var door in doors) await door.StartAsync(_stop.Token).ConfigureAwait(false);
                _doors.Add(address, doors);
                LogOpened(_log, address.Open, address.Encrypted);
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or CryptographicException or OperationCanceledException or System.Net.Sockets.SocketException)
            {
                // It is tried again after the pause. The counter works all the same.
                await CloseAsync(doors).ConfigureAwait(false);
                LogProblem(_log, address.Open, problem.Message);
            }
        }

        _shown = wanted.FirstOrDefault(_doors.ContainsKey) is { } first ? new Shown(first.Open, _authority!.Fingerprint) : null;
    }

    private static async Task CloseAsync(IEnumerable<WebApplication> doors)
    {
        foreach (var door in doors)
        {
            await door.StopAsync().ConfigureAwait(false);
            await door.DisposeAsync().ConfigureAwait(false);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Other devices can connect at {Address}, which leads to {Encrypted}")]
    private static partial void LogOpened(ILogger log, string address, string encrypted);

    [LoggerMessage(Level = LogLevel.Information, Message = "Other devices cannot connect at {Address} any more")]
    private static partial void LogClosed(ILogger log, string address);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Other devices cannot connect at {Address}: {Reason}")]
    private static partial void LogProblem(ILogger log, string address, string reason);

    /// <summary>Both together, so that nobody sees the one without the other.</summary>
    private sealed record Shown(string Address, string Fingerprint);
}
