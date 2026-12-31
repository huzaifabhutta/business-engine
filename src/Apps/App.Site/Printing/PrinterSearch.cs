using System.Net;
using System.Net.Sockets;

namespace App.Site.Printing;

/// <summary>
/// Looks for printers. In a network it only sees whether something takes a connection where receipt printers do. It sends nothing, because
/// it does not know yet what is there.
/// </summary>
/// <param name="printing">Knows which are connected already.</param>
/// <param name="options">Knows the computer and its networks.</param>
internal sealed class PrinterSearch(SitePrinting printing, SiteNodeOptions options)
{
    /// <summary>A computer can also be in networks that exist only inside it.</summary>
    private const int MostNetworks = 3;

    /// <summary>More at the same time would be too much for a cheap router.</summary>
    private const int AtOnce = 128;

    /// <summary>These make files and never paper. Windows brings them along.</summary>
    private static readonly string[] OnlyFiles = ["Microsoft Print to PDF", "Microsoft XPS Document Writer", "OneNote", "Send To OneNote", "Fax"];

    /// <summary>Finds them, those of the computer first.</summary>
    /// <param name="cancel">Stops it.</param>
    public async Task<IReadOnlyList<FoundPrinter>> FindAsync(CancellationToken cancel)
    {
        // The sandbox uses the printers of the real system, so there is nothing to connect.
        if (printing.IsSandbox) return [];
        var known = printing.Settings.Printers.Select(p => p.Address).ToArray();
        var names = (options.Spooler?.List() ?? []).Where(n => !OnlyFiles.Any(f => n.StartsWith(f, StringComparison.OrdinalIgnoreCase)))
            .Select(n => new FoundPrinter(PrinterConnection.Local + n, n))
            .Where(p => !known.Contains(p.Address, StringComparer.OrdinalIgnoreCase)).OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase);

        // One that prints at present would have to talk to two at the same time.
        var hosts = known.Where(a => !PrinterConnection.IsLocal(a)).Select(a => PrinterConnection.Read(a).Host).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. names, .. await FindInNetworksAsync(hosts, cancel).ConfigureAwait(false)];
    }

    private async Task<IEnumerable<FoundPrinter>> FindInNetworksAsync(HashSet<string> known, CancellationToken cancel)
    {
        var own = options.ReadNetworks().Select(n => IPAddress.TryParse(n, out var address) ? address : null).OfType<IPAddress>().Where(NetworkAddress.IsInBuilding).Take(MostNetworks).ToArray();
        var addresses = own.SelectMany(ReadNeighbours).Except(own).Where(a => !known.Contains($"{a}")).ToArray();
        using var places = new SemaphoreSlim(AtOnce);
        var answers = await Task.WhenAll(addresses.Select(TryAsync)).ConfigureAwait(false);
        return addresses.Where((_, i) => answers[i]).Select(a => new FoundPrinter($"{a}", null));

        async Task<bool> TryAsync(IPAddress address)
        {
            await places.WaitAsync(cancel).ConfigureAwait(false);
            try
            {
                return await options.TryPrinter(address, cancel).ConfigureAwait(false);
            }
            finally
            {
                places.Release();
            }
        }
    }

    /// <summary>The addresses that only differ in their last number. Nearly every shop has a network of this size, and a larger one would take minutes.</summary>
    private static IEnumerable<IPAddress> ReadNeighbours(IPAddress own)
    {
        var bytes = own.GetAddressBytes();
        return Enumerable.Range(1, 254).Select(last => new IPAddress([bytes[0], bytes[1], bytes[2], (byte)last]));
    }

    /// <summary>Whether something takes a connection where receipt printers do. The connection ends at once.</summary>
    /// <param name="address">Where to try.</param>
    /// <param name="cancel">Stops it.</param>
    public static async Task<bool> AnswersAsync(IPAddress address, CancellationToken cancel) => await AnswersAsync(new IPEndPoint(address, PrinterConnection.UsualPort), cancel).ConfigureAwait(false);

    /// <summary>The same for any port.</summary>
    /// <param name="place">Where to try.</param>
    /// <param name="cancel">Stops it.</param>
    internal static async Task<bool> AnswersAsync(IPEndPoint place, CancellationToken cancel)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(Patience);
        using var socket = new Socket(place.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(place, limit.Token).ConfigureAwait(false);
            return true;
        }
        catch (Exception problem) when (problem is SocketException || (problem is OperationCanceledException && !cancel.IsCancellationRequested))
        {
            return false;
        }
    }

    /// <summary>Longer than a printer in a slow Wi-Fi needs.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(1);
}
