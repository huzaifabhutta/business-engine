using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Security;
using System.Security.Authentication;
using System.Text.Json;
using Engine.Contracts.Security;
using Engine.Runtime.Requests;
using Engine.Runtime.Settings;
using Engine.Storage.Sync;

namespace Engine.Sync;

/// <summary>Reaches the cloud over the internet.</summary>
public sealed class CloudConnection : IDisposable
{
    private static readonly TimeSpan LongestSilence = TimeSpan.FromSeconds(60);

    private readonly HttpClient _http;
    private readonly SyncIdentity _sender;

    /// <summary>Prepares a connection. Nothing is sent yet.</summary>
    /// <param name="address">The cloud. Without encryption it can only be on this computer.</param>
    /// <param name="sender">Who sends.</param>
    /// <param name="handler">Carries the messages, or null for the internet.</param>
    /// <exception cref="ArgumentException">Others could read what is sent to this address.</exception>
    public CloudConnection(Uri address, SyncIdentity sender, HttpMessageHandler? handler = null)
    {
        _sender = sender;
        _http = CreateClient(address, handler);
    }

    /// <summary>Makes a connection that only talks to a safe address.</summary>
    /// <param name="address">Where the cloud is.</param>
    /// <param name="handler">Other than the network, for tests.</param>
    /// <returns>The connection.</returns>
    internal static HttpClient CreateClient(Uri address, HttpMessageHandler? handler)
    {
        if (!IsSafe(address)) throw new ArgumentException($"The address of the cloud must begin with https://, but it is {address}.", nameof(address));

        // A cloud that sends its callers elsewhere would also send them the key.
        return new HttpClient(handler ?? new SocketsHttpHandler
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

    /// <summary>Brings answers to orders from the internet, and asks what waits. The cloud can take up to half a minute until it has something new.</summary>
    /// <param name="question">The answers, and what is known.</param>
    /// <param name="cancel">Stops waiting. The cloud may still have saved the answers.</param>
    /// <returns>Everything that concerns the site.</returns>
    /// <exception cref="CloudRefusedException">The cloud does not answer this site.</exception>
    /// <exception cref="HttpRequestException">The cloud could not be reached, or has a problem of its own.</exception>
    public async Task<RequestList> AskForRequestsAsync(RequestQuestion question, CancellationToken cancel)
    {
        using var content = Zipped(SyncMessage.Pack(question));
        return await AskAsync(HttpMethod.Post, SyncHeaders.RequestsPath, content, SyncMessage.UnpackRequestsAsync, cancel).ConfigureAwait(false);
    }

    /// <summary>Asks which version of the program this site may get.</summary>
    /// <param name="program">Which program this is. Each edition has its own updates.</param>
    /// <param name="kind">The kind of this computer.</param>
    /// <param name="cancel">Stops waiting.</param>
    /// <returns>The signed text about it, or null if there is none.</returns>
    /// <exception cref="CloudRefusedException">The cloud does not answer this site.</exception>
    /// <exception cref="HttpRequestException">The cloud could not be reached, or has a problem of its own.</exception>
    public async Task<string?> FindUpdateAsync(string program, string kind, CancellationToken cancel)
    {
        var text = await AskAsync(HttpMethod.Get, $"{SyncHeaders.UpdatePath}?program={program}&kind={kind}", null, ReadTextAsync, cancel).ConfigureAwait(false);
        return text.Length > 0 ? text : null;
    }

    /// <summary>Asks for a new licence.</summary>
    /// <param name="computerKey">The public key of this computer. The licence is only for it.</param>
    /// <param name="cancel">Cancels the question.</param>
    /// <returns>The signed licence.</returns>
    /// <exception cref="CloudRefusedException">There is none for this computer.</exception>
    public async Task<string> RenewLicenceAsync(string computerKey, CancellationToken cancel)
    {
        using var content = new StringContent(computerKey);
        return await AskAsync(HttpMethod.Post, SyncHeaders.LicencePath, content, ReadTextAsync, cancel).ConfigureAwait(false);
    }

    /// <summary>Leaves the recovery key of the backups, so that it is not only on the computer that may break.</summary>
    /// <param name="key">The key as people write it.</param>
    /// <param name="cancel">Cancels the work.</param>
    /// <returns>A task that ends when the service has it.</returns>
    /// <exception cref="CloudRefusedException">It does not take keys of this site.</exception>
    public async Task KeepRecoveryKeyAsync(SecretText key, CancellationToken cancel)
    {
        using var content = new StringContent(key.Reveal());
        await AskAsync(HttpMethod.Post, SyncHeaders.RecoveryKeyPath, content, ReadTextAsync, cancel).ConfigureAwait(false);
    }

    /// <summary>Gets the file of a version, and goes on where an earlier try ended.</summary>
    /// <param name="program">Which program this is. Each edition has its own updates.</param>
    /// <param name="kind">The kind of this computer.</param>
    /// <param name="version">The version.</param>
    /// <param name="file">Where to write it. It already has the beginning, up to its position.</param>
    /// <param name="cancel">Stops the download. What was written stays.</param>
    /// <returns>A task that ends when all is there.</returns>
    /// <exception cref="CloudRefusedException">The cloud does not offer this version any more.</exception>
    /// <exception cref="HttpRequestException">The connection broke, or nothing came for a while.</exception>
    public async Task DownloadUpdateAsync(string program, string kind, string version, Stream file, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(file);
        using var request = CreateRequest(HttpMethod.Get, $"{SyncHeaders.UpdateFilePath}?program={program}&kind={kind}&version={version}", null);
        if (file.Position > 0) request.Headers.Range = new RangeHeaderValue(file.Position, null);
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false);
        await CheckAsync(response, cancel).ConfigureAwait(false);

        // Something between us may ignore the wish and send all of it.
        if (response.StatusCode != HttpStatusCode.PartialContent && file.Position > 0) file.SetLength(0);
        var answer = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
        await using (answer.ConfigureAwait(false)) await CopyAsync(answer, file, cancel).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public void Dispose() => _http.Dispose();

    private static async Task<string> ReadTextAsync(Stream answer, CancellationToken cancel)
    {
        using var reader = new StreamReader(answer);
        return await reader.ReadToEndAsync(cancel).ConfigureAwait(false);
    }

    private async Task<T> PostAsync<T>(string path, byte[] message, CancellationToken cancel)
        where T : class
    {
        using var content = Zipped(message);
        return await AskAsync(
            HttpMethod.Post, path, content,
            async (answer, stop) => await JsonSerializer.DeserializeAsync<T>(answer, JsonSerializerOptions.Web, stop).ConfigureAwait(false)
                ?? throw new JsonException("The cloud answered nothing."),
            cancel).ConfigureAwait(false);
    }

    private static ByteArrayContent Zipped(byte[] message)
    {
        var content = new ByteArrayContent(message);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        content.Headers.ContentEncoding.Add("gzip");
        return content;
    }

    private async Task<T> AskAsync<T>(HttpMethod method, string path, HttpContent? content, Func<Stream, CancellationToken, Task<T>> read, CancellationToken cancel)
    {
        using var request = CreateRequest(method, path, content);
        using var response = await _http.SendAsync(request, cancel).ConfigureAwait(false);
        await CheckAsync(response, cancel).ConfigureAwait(false);
        return await read(await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false), cancel).ConfigureAwait(false);
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path, HttpContent? content)
    {
        var request = new HttpRequestMessage(method, path) { Content = content };
        request.Headers.Add(SyncHeaders.BusinessId, $"{_sender.BusinessId}");
        request.Headers.Add(SyncHeaders.SiteId, $"{_sender.SiteId}");
        request.Headers.Add(SyncHeaders.NodeId, $"{_sender.NodeId}");
        request.Headers.Add(SyncHeaders.SiteKey, _sender.Key.Reveal());
        return request;
    }

    /// <summary>Copies a long file. A connection that is silent for a while is broken, however long the whole file takes.</summary>
    private static async Task CopyAsync(Stream source, Stream target, CancellationToken cancel)
    {
        var buffer = new byte[81_920];
        using var silence = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        while (true)
        {
            silence.CancelAfter(LongestSilence);
            int count;
            try
            {
                count = await source.ReadAsync(buffer, silence.Token).ConfigureAwait(false);
            }
            catch (Exception problem) when (problem is IOException || (problem is OperationCanceledException && !cancel.IsCancellationRequested))
            {
                throw new HttpRequestException("The connection to the cloud broke during a download.", problem);
            }

            if (count == 0) return;
            await target.WriteAsync(buffer.AsMemory(0, count), cancel).ConfigureAwait(false);
        }
    }

    /// <summary>Throws what the cloud refused.</summary>
    /// <param name="response">Its answer.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>When it did not refuse.</returns>
    internal static async Task CheckAsync(HttpResponseMessage response, CancellationToken cancel)
    {
        if (response.IsSuccessStatusCode) return;
        if ((int)response.StatusCode is >= 400 and < 500 && response.Content.Headers.ContentType?.MediaType == "application/json"
            && await response.Content.ReadFromJsonAsync<Refusal>(cancel).ConfigureAwait(false) is { Code: not null, Message: not null } refusal)
        {
            throw new CloudRefusedException(refusal.Code, refusal.Message);
        }

        throw new HttpRequestException($"The cloud answered with status {(int)response.StatusCode}.", null, response.StatusCode);
    }

    private sealed record Refusal(string? Code, string? Message);
}
