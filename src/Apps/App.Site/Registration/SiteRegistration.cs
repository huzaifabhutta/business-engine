using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Online;
using Engine.Runtime.Security;
using Engine.Storage;
using Engine.Sync;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace App.Site.Registration;

/// <summary>
/// Connects this computer to a branch with a licence key. Only somebody who sits at this computer can do it. With the key of a replacement, it gets all
/// records of the computer before it. A computer that is in use already can only get the records of its own branch in this way.
/// </summary>
/// <param name="database">The database of this computer, or null if it is damaged.</param>
/// <param name="folder">Where it is.</param>
/// <param name="options">How the program was started.</param>
internal sealed class SiteRegistration(SqliteDatabase? database, DataFolder folder, SiteNodeOptions options) : IAsyncDisposable
{
    /// <summary>Where the setup of the Windows app sends the key, and asks how far a replacement is.</summary>
    public const string Address = "/screens/connection";

    /// <summary>Where it sends the new PIN, so that the records are fetched.</summary>
    public const string RecordsAddress = "/screens/connection/records";

    /// <summary>Where it asks which device it is.</summary>
    public const string DeviceAddress = "/screens/connection/device";

    private const int LongestCode = 100;
    private readonly SemaphoreSlim _one = new(1);

    private readonly ComputerTakeover _takeover = new(database, folder, options);

    /// <summary>Ends when the program has to start again with the records of the computer before this one.</summary>
    public Task Ready => _takeover.Ready;

    /// <summary>Adds the addresses.</summary>
    /// <param name="web">The pages of this computer.</param>
    public void Map(WebApplication web)
    {
        Add(HttpMethods.Get, Address, (_, _) => Task.FromResult<object?>(_takeover.Look()));
        Add(HttpMethods.Post, Address, async (http, cancel) => await ConnectAsync(http, cancel).ConfigureAwait(false));
        Add(HttpMethods.Post, RecordsAddress, async (http, cancel) =>
        {
            var typed = await LocalDoor.ReadAsync<TypedPin>(http, cancel).ConfigureAwait(false);
            _takeover.Start(new SecretText(typed.Pin), new SecretText(typed.DeviceKey));
            return _takeover.Look();
        });
        Add(HttpMethods.Post, DeviceAddress, async (http, cancel) =>
            new FoundDevice(await _takeover.FindDeviceAsync(new SecretText((await LocalDoor.ReadAsync<DeviceQuestion>(http, cancel).ConfigureAwait(false)).DeviceKey), cancel).ConfigureAwait(false)));

        void Add(string method, string address, Func<HttpContext, CancellationToken, Task<object?>> answer) => LocalDoor.Add(web, method, address, answer);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _takeover.DisposeAsync().ConfigureAwait(false);
        _one.Dispose();
    }

    private async Task<ConnectedSite> ConnectAsync(HttpContext http, CancellationToken cancel)
    {
        if (options.Cloud is not { } cloud) throw new RefusedException("connection.not-offered", "This program is not connected to an online service.");
        if ((await LocalDoor.ReadAsync<TypedCode>(http, cancel).ConfigureAwait(false)).Code is not { Length: > 0 and <= LongestCode } code) throw Unknown();
        await _one.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            var here = database is null ? null : await database.FindSiteAsync(cancel).ConfigureAwait(false);

            // Kept before it is sent. If the answer gets lost, the same key works with the same code again.
            var key = folder.FindPreparedKey() ?? LongSecret.Create(new SystemSecretSource());
            folder.PrepareKey(key, null);
            var site = await SiteConnector.ConnectAsync(cloud, new SecretText(code), key, [.. options.Modules.Select(m => m.Name)], (database is null || here is not null, here?.SiteId), null, cancel).ConfigureAwait(false);
            folder.PrepareKey(key, site.SiteId);
            if (site.IsReplacement) _takeover.Begin(site, key);
            return site;
        }
        finally
        {
            _one.Release();
        }
    }

    private static RefusedException Unknown() => new("connection.code-wrong", "This key is not right, was already used, or is older than 7 days.");

    private sealed record TypedCode(string? Code);

    private sealed record TypedPin(string Pin, string DeviceKey);

    private sealed record DeviceQuestion(string DeviceKey);
}
