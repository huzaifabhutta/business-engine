using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using Engine.Contracts.Tax;

namespace Connectors.Punjab;

/// <summary>
/// Sends invoices to the Punjab Revenue Authority, as in its technical specification 1.2 for software fiscal devices. The authority's own
/// program runs on the computer of the site and passes them on. Whether that program is for testing or for real invoices was chosen
/// when it was installed, and it does not say so. That is why the engine never uses one registration for both.
/// </summary>
public sealed class PunjabConnector : ITaxConnector, IDisposable
{
    /// <summary>Where the authority's program listens on the computer of the site.</summary>
    public static readonly Uri ServiceAddress = new("http://localhost:8524");

    private const int LongestReply = 10_000;

    private readonly HttpClient _http;

    /// <summary>Prepares the connection. Nothing is sent yet.</summary>
    /// <param name="address">Where the authority's program listens.</param>
    public PunjabConnector(Uri address)
    {
        // A sale must never leave the computer by itself. The authority's program sends it on, encrypted.
        if (!address.IsLoopback) throw new ArgumentException("The program of the tax authority must run on this computer.", nameof(address));

        // A new connection each time. If an old one closed at the wrong moment, nobody would know whether the invoice arrived.
        var handler = new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, PooledConnectionLifetime = TimeSpan.Zero };
        _http = new HttpClient(handler) { BaseAddress = address, Timeout = Timeout.InfiniteTimeSpan, MaxResponseContentBufferSize = 1_000_000 };
    }

    /// <inheritdoc/>
    public string Authority => "PRA";

    /// <inheritdoc/>
    public string? FindGap(TaxDocument document)
    {
        if (!IsRegistration(document.Registration)) return TaxReasons.RegistrationMissing;
        return document.Lines.All(l => l.Classification is { } code && IsClassification(code)) ? null : TaxReasons.ClassificationMissing;
    }

    /// <inheritdoc/>
    public bool IsRegistration(string registration) => IsNumber(registration, 1, 18);

    /// <inheritdoc/>
    public bool IsClassification(string classification) => IsNumber(classification, 8, 8);

    /// <inheritdoc/>
    public string Write(TaxDocument document) => PunjabInvoice.Write(document);

    /// <inheritdoc/>
    public async Task<bool> IsReadyAsync(CancellationToken cancel)
    {
        try
        {
            using var answer = await _http.GetAsync("/api/IMSFiscal/get", cancel).ConfigureAwait(false);

            // Another program could use the same port.
            return answer.IsSuccessStatusCode
                && (await answer.Content.ReadAsStringAsync(cancel).ConfigureAwait(false)).Contains("Service is responding", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception problem) when (problem is HttpRequestException or SocketException)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task<TaxReply> SendAsync(string request, CancellationToken cancel)
    {
        using var content = new StringContent(request, Encoding.UTF8, new MediaTypeHeaderValue("application/json"));
        try
        {
            using var answer = await _http.PostAsync("/api/IMSFiscal/GetInvoiceNumberByModel", content, cancel).ConfigureAwait(false);
            var text = (await answer.Content.ReadAsStringAsync(cancel).ConfigureAwait(false)).Replace("\0", string.Empty, StringComparison.Ordinal);
            return new TaxReply(PunjabAnswer.Read(text), text.Length <= LongestReply ? text : text[..LongestReply]);
        }
        catch (Exception problem) when (problem is SocketException or HttpRequestException { HttpRequestError: HttpRequestError.ConnectionError })
        {
            // There was never a connection, so it cannot have arrived.
            return new TaxReply(new TaxResult(TaxStatus.Pending, null, null, TaxReasons.ServiceOff), null);
        }
        catch (HttpRequestException)
        {
            return new TaxReply(new TaxResult(TaxStatus.Uncertain, null, null, TaxReasons.NoAnswer), null);
        }
    }

    /// <inheritdoc/>
    public TaxResult? Recognise(string taxNumber) => PunjabAnswer.IsTaxNumber(taxNumber) ? PunjabAnswer.Issue(taxNumber.ToUpperInvariant()) : null;

    /// <inheritdoc/>
    public void Dispose() => _http.Dispose();

    internal static bool IsNumber(string? text, int shortest, int longest) =>
        text is not null && text.Length >= shortest && text.Length <= longest && text.All(char.IsAsciiDigit);
}
