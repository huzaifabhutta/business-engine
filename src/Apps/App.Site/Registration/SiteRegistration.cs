using System.Net.Sockets;
using System.Text.Json;
using App.Web.Identity;
using Engine.Contracts.Security;
using Engine.Runtime.Json;
using Engine.Runtime.Online;
using Engine.Runtime.Security;
using Engine.Storage;
using Engine.Sync;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace App.Site.Registration;

/// <summary>
/// Connects this computer to a business that was registered online. Only somebody who sits at this computer can do it, and only before a site was
/// set up here.
/// </summary>
internal sealed class SiteRegistration(SqliteDatabase database, DataFolder folder, SiteNodeOptions options) : IDisposable
{
    /// <summary>Where the setup of the Windows app sends the code.</summary>
    public const string Address = "/screens/connection";

    private const int LongestCode = 100;
    private readonly SemaphoreSlim _one = new(1);

    /// <summary>Other than the network, for tests.</summary>
    internal HttpMessageHandler? Handler { get; init; }

    /// <summary>Adds the address.</summary>
    /// <param name="web">The pages of this computer.</param>
    public void Map(WebApplication web) => web.MapPost(Address, async (HttpContext http) =>
    {
        http.Response.Headers.CacheControl = "no-store";
        var (status, answer) = await AnswerAsync(http).ConfigureAwait(false);
        http.Response.StatusCode = status;
        await http.Response.WriteAsJsonAsync(answer, EngineJson.Options, http.RequestAborted).ConfigureAwait(false);
    });

    /// <inheritdoc/>
    public void Dispose() => _one.Dispose();

    private static (int Status, object Answer) Refuse(string code, string message) => (StatusCodes.Status409Conflict, new { code, message });

    private async Task<(int Status, object Answer)> AnswerAsync(HttpContext http)
    {
        // Other pages in the browser cannot send JSON here without being asked first, and nobody answers that question.
        if (!ThisComputer.IsAsking(http)) return Refuse("site.other-computer", "This is only possible on the computer where the engine runs.");
        if (!http.Request.HasJsonContentType()) return Refuse("request.invalid", "The content type must be application/json.");
        if (options.Cloud is not { } cloud) return Refuse("connection.not-offered", "This program is not connected to an online service.");
        try
        {
            var typed = await http.Request.ReadFromJsonAsync<TypedCode>(JsonSerializerOptions.Web, http.RequestAborted).ConfigureAwait(false);
            if (typed?.Code is not { Length: > 0 and <= LongestCode } code) return Refuse("connection.code-wrong", "This code is not right, was already used, or is older than 7 days.");
            return (StatusCodes.Status200OK, await ConnectAsync(cloud, new SecretText(code), http.RequestAborted).ConfigureAwait(false));
        }
        catch (CloudRefusedException refusal)
        {
            return Refuse(refusal.Code, refusal.Message);
        }
        catch (JsonException)
        {
            return Refuse("request.invalid", "The question or the answer was not complete.");
        }
        catch (Exception problem) when (problem is HttpRequestException or SocketException or IOException
            || (problem is OperationCanceledException && !http.RequestAborted.IsCancellationRequested))
        {
            return Refuse("connection.no-internet", "The online service does not answer. Check the internet connection and try again.");
        }
    }

    private async Task<ConnectedSite> ConnectAsync(Uri cloud, SecretText code, CancellationToken cancel)
    {
        await _one.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            if (await database.FindSiteAsync(cancel).ConfigureAwait(false) is not null)
                throw new CloudRefusedException("settings.exist", "This computer already belongs to a site.");

            // Kept before it is sent. If the answer gets lost, the same key works with the same code again.
            var key = folder.FindPreparedKey() ?? LongSecret.Create(new SystemSecretSource());
            folder.PrepareKey(key, null);
            var site = await SiteConnector.ConnectAsync(cloud, code, key, [.. options.Modules.Select(m => m.Name)], Handler, cancel).ConfigureAwait(false);
            folder.PrepareKey(key, site.SiteId);
            return site;
        }
        finally
        {
            _one.Release();
        }
    }

    private sealed record TypedCode(string? Code);
}
