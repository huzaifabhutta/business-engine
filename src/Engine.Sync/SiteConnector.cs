using System.Net.Http.Json;
using System.Text.Json;
using Engine.Contracts.Security;
using Engine.Runtime.Json;
using Engine.Runtime.Online;

namespace Engine.Sync;

/// <summary>Sends the code of an owner to the cloud. The computer has no key there yet, so this is the only question without one.</summary>
public static class SiteConnector
{
    private static readonly TimeSpan LongestAnswer = TimeSpan.FromSeconds(30);

    /// <summary>Connects this computer.</summary>
    /// <param name="cloud">Where the cloud is.</param>
    /// <param name="code">What the owner typed.</param>
    /// <param name="key">The key that this computer made for itself.</param>
    /// <param name="modules">The modules that this program has.</param>
    /// <param name="use">Whether this computer has records already, and of which site, if they can still be read.</param>
    /// <param name="handler">Other than the network, for tests.</param>
    /// <param name="cancel">Stops waiting.</param>
    /// <returns>The site that this computer belongs to from now on.</returns>
    /// <exception cref="CloudRefusedException">When the code does not work.</exception>
    public static async Task<ConnectedSite> ConnectAsync(Uri cloud, SecretText code, SecretText key, IReadOnlyList<string> modules, (bool IsInUse, Guid? SiteId) use, HttpMessageHandler? handler, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(key);
        using var http = CloudConnection.CreateClient(cloud, handler);
        http.Timeout = LongestAnswer;
        using var response = await http.PostAsJsonAsync(SyncHeaders.ConnectionPath, new ConnectionQuestion(code.Reveal(), key.Reveal(), modules, use.IsInUse, use.SiteId), JsonSerializerOptions.Web, cancel).ConfigureAwait(false);
        await CloudConnection.CheckAsync(response, cancel).ConfigureAwait(false);
        return await response.Content.ReadFromJsonAsync<ConnectedSite>(EngineJson.Options, cancel).ConfigureAwait(false) ?? throw new JsonException("The cloud answered nothing.");
    }
}
