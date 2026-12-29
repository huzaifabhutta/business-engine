using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Security;
using System.Security.Authentication;
using System.Text.Json;
using Engine.Runtime.Settings;
using Engine.Storage.Sync;

namespace Engine.Sync;

/// <summary>Reaches the cloud over the internet.</summary>
public sealed class CloudConnection : IDisposable
{
    private readonly HttpClient _http;
    private readonly SyncIdentity _sender;

    /// <summary>Prepares a connection. Nothing is sent yet.</summary>
    /// <param name="address">The cloud. Without encryption it can only be on this computer.</param>
    /// <param name="sender">Who sends.</param>
    /// <param name="handler">Carries the messages, or null for the internet.</param>
    /// <exception cref="ArgumentException">Others could read what is sent to this address.</exception>
    public CloudConnection(Uri address, SyncIdentity sender, HttpMessageHandler? handler = null)
    {
        if (!IsSafe(address)) throw new ArgumentException($"The address of the cloud must begin with https://, but it is {address}.", nameof(address));
        _sender = sender;

        // A cloud that sends its callers elsewhere would also send them the key.
        _http = new HttpClient(handler ?? new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            ConnectTimeout = TimeSpan.FromSeconds(15),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),

            // Some versions of Windows still offer older ones.
            SslOptions = new SslClientAuthenticationOptions { EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13 },
        })
        {
            BaseAddress = address,
            Timeout = TimeSpan.FromSeconds(100),
        };
    }

    /// <summary>Whether records and keys may be sent to an address.</summary>
    /// <param name="address">The address.</param>
    /// <returns>True if they are encrypted, or never leave this computer.</returns>
    public static bool IsSafe(Uri address) =>
        address.IsAbsoluteUri && (address.Scheme == Uri.UriSchemeHttps || (address.Scheme == Uri.UriSchemeHttp && address.IsLoopback));

    /// <summary>Sends a batch.</summary>
    /// <param name="batch">The records.</param>
    /// <param name="cancel">Stops waiting. The cloud may still have saved them.</param>
    /// <returns>What the cloud has now.</returns>
    /// <exception cref="CloudRefusedException">The cloud does not accept them.</exception>
    /// <exception cref="HttpRequestException">The cloud could not be reached, or has a problem of its own.</exception>
    public Task<SyncAnswer> SendAsync(SyncBatch batch, CancellationToken cancel) =>
        PostAsync<SyncAnswer>(SyncHeaders.BatchPath, SyncMessage.Pack(batch), cancel);

    /// <summary>Lets the cloud compare the figures of the site with its own.</summary>
    /// <param name="comparison">The figures.</param>
    /// <param name="cancel">Stops waiting.</param>
    /// <returns>The differences.</returns>
    /// <exception cref="CloudRefusedException">The cloud cannot compare now.</exception>
    /// <exception cref="HttpRequestException">The cloud could not be reached, or has a problem of its own.</exception>
    public Task<SyncDifference[]> CompareAsync(SyncComparison comparison, CancellationToken cancel) =>
        PostAsync<SyncDifference[]>(SyncHeaders.ComparisonPath, SyncMessage.Pack(comparison), cancel);

    /// <summary>Asks for the settings that the site does not have yet.</summary>
    /// <param name="after">The version of the site, or 0 for all settings.</param>
    /// <param name="cancel">Stops waiting.</param>
    /// <returns>The settings.</returns>
    /// <exception cref="CloudRefusedException">The cloud does not give any.</exception>
    /// <exception cref="HttpRequestException">The cloud could not be reached, or has a problem of its own.</exception>
    public Task<SettingsDownload> ReadSettingsAsync(long after, CancellationToken cancel) => AskAsync(
        HttpMethod.Get, string.Create(CultureInfo.InvariantCulture, $"{SyncHeaders.SettingsPath}?after={after}"), null, SyncMessage.UnpackSettingsAsync, cancel);

    /// <summary>Asks for records of the site, for a computer that replaces another one.</summary>
    /// <param name="table">The table.</param>
    /// <param name="after">The keys of the last row that is here, or null.</param>
    /// <param name="cancel">Stops waiting.</param>
    /// <returns>The next rows.</returns>
    /// <exception cref="CloudRefusedException">The cloud does not give any.</exception>
    /// <exception cref="HttpRequestException">The cloud could not be reached, or has a problem of its own.</exception>
    public Task<SyncRows> ReadRowsAsync(string table, string? after, CancellationToken cancel) => AskAsync(
        HttpMethod.Get, $"{SyncHeaders.RecordsPath}?table={table}{(after is null ? string.Empty : $"&after={Uri.EscapeDataString(after)}")}", null, SyncMessage.UnpackRowsAsync, cancel);

    /// <inheritdoc/>
    public void Dispose() => _http.Dispose();

    private async Task<T> PostAsync<T>(string path, byte[] message, CancellationToken cancel)
        where T : class
    {
        using var content = new ByteArrayContent(message);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        content.Headers.ContentEncoding.Add("gzip");
        return await AskAsync(
            HttpMethod.Post, path, content,
            async (answer, stop) => await JsonSerializer.DeserializeAsync<T>(answer, JsonSerializerOptions.Web, stop).ConfigureAwait(false)
                ?? throw new JsonException("The cloud answered nothing."),
            cancel).ConfigureAwait(false);
    }

    private async Task<T> AskAsync<T>(HttpMethod method, string path, HttpContent? content, Func<Stream, CancellationToken, Task<T>> read, CancellationToken cancel)
    {
        using var request = new HttpRequestMessage(method, path) { Content = content };
        request.Headers.Add(SyncHeaders.BusinessId, $"{_sender.BusinessId}");
        request.Headers.Add(SyncHeaders.SiteId, $"{_sender.SiteId}");
        request.Headers.Add(SyncHeaders.NodeId, $"{_sender.NodeId}");
        request.Headers.Add(SyncHeaders.SiteKey, _sender.Key.Reveal());

        using var response = await _http.SendAsync(request, cancel).ConfigureAwait(false);
        if (response.IsSuccessStatusCode)
            return await read(await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false), cancel).ConfigureAwait(false);
        if ((int)response.StatusCode is >= 400 and < 500 && response.Content.Headers.ContentType?.MediaType == "application/json"
            && await response.Content.ReadFromJsonAsync<Refusal>(cancel).ConfigureAwait(false) is { Code: not null, Message: not null } refusal)
        {
            throw new CloudRefusedException(refusal.Code, refusal.Message);
        }

        throw new HttpRequestException($"The cloud answered with status {(int)response.StatusCode}.", null, response.StatusCode);
    }

    private sealed record Refusal(string? Code, string? Message);
}
