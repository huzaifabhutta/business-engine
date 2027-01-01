using App.Site.Recovery;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Online;
using Engine.Runtime.Recovery;
using Engine.Runtime.Security;
using Engine.Storage;
using Engine.Sync;

namespace App.Site.Registration;

/// <summary>
/// Takes the place of another computer while the program runs. The records come into a file beside the database, and the next start puts it in
/// its place. If the computer stops in between, the owner chooses a PIN again, and it goes on where it was.
/// </summary>
/// <param name="database">The database of this computer, or null if it is damaged. It has all records after the next start.</param>
/// <param name="folder">Where both are.</param>
/// <param name="options">How the program was started.</param>
internal sealed class ComputerTakeover(SqliteDatabase? database, DataFolder folder, SiteNodeOptions options) : IAsyncDisposable
{
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly CancellationTokenSource _stop = new();
    private readonly Lock _lock = new();
    private Task _work = Task.CompletedTask;
    private long _records;
    private string? _problem;

    /// <summary>Ends when the program has to start again with the records.</summary>
    public Task Ready => _ready.Task;

    /// <summary>Other than the network, for tests.</summary>
    internal HttpMessageHandler? Handler { get; init; }

    /// <summary>Waits between two tries.</summary>
    internal Func<TimeSpan, CancellationToken, Task> Wait { get; init; } = Task.Delay;

    /// <summary>Keeps which computer it replaces, also if this one is switched off now.</summary>
    /// <param name="site">What the online service answered.</param>
    /// <param name="key">The key that proves it from now on.</param>
    public void Begin(ConnectedSite site, SecretText key)
    {
        lock (_lock)
        {
            // The same key typed again changes nothing. What has arrived already stays.
            if (folder.FindReplacement() is { } known && known.Code.SiteId == site.SiteId && known.Code.Key.Reveal() == key.Reveal()) return;
            folder.SaveReplacement(new ReplacementCode(site.BusinessId, site.SiteId, key), new SystemIdSource(options.Time).Create());
            (_records, _problem) = (0, null);
        }
    }

    /// <summary>How far it is.</summary>
    public TakeoverState Look()
    {
        lock (_lock)
        {
            if (_ready.Task.IsCompleted) return new TakeoverState(TakeoverStep.Complete, _records, null, null, null);
            return folder.FindReplacement() is not { } known ? new TakeoverState(TakeoverStep.None, 0, _problem, null, null)
                : new TakeoverState(_work.IsCompleted ? TakeoverStep.WaitsForPin : TakeoverStep.Downloading, Interlocked.Read(ref _records), _problem, known.Code.BusinessId, known.Code.SiteId);
        }
    }

    /// <summary>Gets the records. It goes on in the background.</summary>
    /// <param name="pin">The new PIN of the owner.</param>
    /// <param name="deviceKey">The key that this computer made for itself. It becomes the first counter of the site.</param>
    /// <exception cref="RefusedException">The PIN is too simple, or there is nothing to get.</exception>
    public void Start(SecretText pin, SecretText deviceKey)
    {
        PinHasher.CheckPin(pin);
        if (deviceKey.Reveal().Length < LongSecret.MinimumLength) throw new RefusedException("device.key-weak", "The key of the device is too short.");
        lock (_lock)
        {
            if (!_work.IsCompleted || _ready.Task.IsCompleted) return;
            var (code, nodeId) = folder.FindReplacement() ?? throw new RefusedException("connection.code-wrong", "Enter the licence key first.");
            (_records, _problem) = (0, null);
            _work = Task.Run(() => RunAsync(code, nodeId, pin, deviceKey));
        }
    }

    /// <summary>Which device has a key. The app asks for it after the program started again, because the site gave it another ID than it had before.</summary>
    /// <param name="key">What only that device knows.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>Its ID, or null if no device has this key.</returns>
    public async Task<Guid?> FindDeviceAsync(SecretText key, CancellationToken cancel)
    {
        if (database is null || await database.FindSiteAsync(cancel).ConfigureAwait(false) is not { } site) return null;
        var transaction = await database.BeginReadAsync(site.BusinessId, site.SiteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            var hash = LongSecret.Hash(key);
            return (await transaction.Devices.ReadAsync(cancel).ConfigureAwait(false)).FirstOrDefault(d => d.KeyHash == hash)?.DeviceId;
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _work.ConfigureAwait(false);
        _stop.Dispose();
    }

    private async Task RunAsync(ReplacementCode code, Guid nodeId, SecretText pin, SecretText deviceKey)
    {
        try
        {
            using var file = folder.CreateDownload();
            var download = new RecordsDownload(options, folder.FindComputerKey(options.LicenceKeys)) { Handler = Handler, Wait = Wait, Counted = c => Interlocked.Add(ref _records, c) };
            await download.RunAsync(
                file, code, nodeId, (engine, context) => engine.ExecuteAsync(new RenewAccess(null, deviceKey, pin), context, _stop.Token), _stop.Token).ConfigureAwait(false);
            file.Dispose();
            folder.BeginReplaced(code, file, nodeId, options.Time.GetUtcNow());
            _ready.TrySetResult();
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
            // The program stops. The next time it goes on from here.
        }
        catch (CloudRefusedException refusal)
        {
            // This key will never work again. The next one may be for another site.
            if (refusal.Code is "sync.unknown-site" or "sync.replaced" or "sync.other-computer") folder.ForgetReplacement();
            _problem = refusal.Message;
        }
        catch (Exception problem) when (problem is IOException or RefusedException or UnauthorizedAccessException)
        {
            _problem = problem.Message;
        }
    }
}
