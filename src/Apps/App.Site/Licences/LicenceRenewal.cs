using System.Net.Sockets;
using System.Security.Cryptography;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Runtime.Licences;
using Engine.Storage;
using Engine.Storage.Sync;
using Engine.Sync;
using Microsoft.Extensions.Logging;

namespace App.Site.Licences;

/// <summary>
/// Renews the licence of this computer at the start and then every day, also before the site goes live. Nobody has to do anything, and as long as
/// the last licence is valid, nobody notices when there is no internet.
/// </summary>
internal sealed partial class LicenceRenewal : IAsyncDisposable
{
    /// <summary>How old a licence gets before it is renewed.</summary>
    internal static readonly TimeSpan Age = TimeSpan.FromDays(1);

    /// <summary>The code when nobody answered.</summary>
    internal const string Unreachable = "cloud.unreachable";

    /// <summary>Nobody entered the code of a registered business here.</summary>
    internal const string NotConnected = "cloud.not-connected";

    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _one = new(1);
    private readonly SqliteDatabase _database;
    private readonly IEngine _engine;
    private readonly Uri _cloud;
    private readonly Guid _nodeId;
    private readonly (Func<SecretText?> FindCloud, string Computer) _keys;
    private readonly TimeProvider _time;
    private readonly ILogger<LicenceRenewal> _log;
    private readonly Wish _wish;
    private readonly Task _work;

    /// <summary>Starts to renew.</summary>
    /// <param name="database">The database of the site.</param>
    /// <param name="engine">Keeps the licence.</param>
    /// <param name="cloud">The address of the online service.</param>
    /// <param name="nodeId">This computer.</param>
    /// <param name="keys">The key of the site for the cloud, and the public key of this computer.</param>
    /// <param name="time">The clock.</param>
    /// <param name="wish">Knows when somebody wants a new one now.</param>
    /// <param name="pause">How often to look, and how long to wait at most after a failure. A computer that slept notices soon that a day has passed.</param>
    /// <param name="log">Where problems go.</param>
    public LicenceRenewal(
        SqliteDatabase database, IEngine engine, Uri cloud, Guid nodeId, (Func<SecretText?> FindCloud, string Computer) keys, TimeProvider time, Wish wish,
        TimeSpan pause, ILogger<LicenceRenewal> log)
    {
        (_database, _engine, _cloud, _nodeId, _keys, _time, _wish, _log) = (database, engine, cloud, nodeId, keys, time, wish, log);
        _work = Task.Run(() => RunAsync(pause));
    }

    /// <summary>Why the last renewal did not work, or null if it did or none was tried yet.</summary>
    public string? Problem { get; private set; }

    /// <summary>Asks for a new licence now.</summary>
    /// <param name="cancel">Cancels the question.</param>
    /// <returns>Null if there is one, or the code of the reason why not.</returns>
    public async Task<string?> RenewAsync(CancellationToken cancel)
    {
        if (await _database.FindSiteAsync(cancel).ConfigureAwait(false) is not { } site) return "site.not-set-up";
        if (_keys.FindCloud() is not { } key) return NotConnected;
        await _one.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            using var connection = new CloudConnection(_cloud, new SyncIdentity(site.BusinessId, site.SiteId, _nodeId, key));
            var licence = await connection.RenewLicenceAsync(_keys.Computer, cancel).ConfigureAwait(false);

            // Nobody at the site sends this command, so the audit entry has no person.
            await _engine.ExecuteAsync(new ReceiveLicence(licence), new CommandContext(Guid.NewGuid(), site.BusinessId, site.SiteId, _nodeId, Guid.Empty, _time.GetUtcNow()), cancel)
                .ConfigureAwait(false);
            return null;
        }
        catch (CloudRefusedException refusal)
        {
            LogProblem(_log, refusal.Code, refusal.Message);
            return refusal.Code;
        }
        catch (CommandRefusedException refusal)
        {
            LogProblem(_log, refusal.Code, refusal.Message);
            return refusal.Code;
        }
        catch (Exception problem) when (problem is HttpRequestException or SocketException or IOException || (problem is OperationCanceledException && !cancel.IsCancellationRequested))
        {
            // This happens every day somewhere, and only matters when it lasts for weeks. Then the warning comes from the licence itself.
            return Unreachable;
        }
        finally
        {
            _one.Release();
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _work.ConfigureAwait(false);
        _stop.Dispose();
        _one.Dispose();
    }

    private async Task RunAsync(TimeSpan pause)
    {
        try
        {
            while (await _database.FindSiteAsync(_stop.Token).ConfigureAwait(false) is null) await Task.Delay(SyncSender.Pause, _time, _stop.Token).ConfigureAwait(false);
            var (failures, renewed, isAsked) = (0, DateTimeOffset.MinValue, false);
            while (true)
            {
                if (isAsked || (_time.GetUtcNow() - renewed).Duration() >= Age)
                {
                    // The time from before, because the clock may be corrected while the answer is on its way.
                    var asked = _time.GetUtcNow();

                    // A refusal ends only when support does something, so asking for it every few minutes would help nobody.
                    Problem = await RenewAsync(_stop.Token).ConfigureAwait(false);
                    failures = Problem == Unreachable ? failures + 1 : 0;
                    if (Problem is null) renewed = asked;
                }

                var wait = failures > 0 ? SyncSender.WaitAfter(failures, RandomNumberGenerator.GetInt32(50, 101)) : pause;
                isAsked = await _wish.WaitAsync(wait < pause ? wait : pause, _stop.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
            // The program stops.
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The licence was not renewed: {Code}. {Reason}")]
    private static partial void LogProblem(ILogger log, string code, string reason);
}
