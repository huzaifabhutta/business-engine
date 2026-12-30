namespace App.Site;

/// <summary>The first start of a new version. It uses the real records, and nothing outside of this computer notices it.</summary>
internal static class SiteTrial
{
    /// <summary>Starts everything once, asks for the first page as a browser would, and ends.</summary>
    /// <param name="options">How the site runs otherwise.</param>
    /// <param name="cancel">Stops the trial.</param>
    /// <exception cref="IOException">This version does not work here. The message says why.</exception>
    public static async Task RunAsync(SiteNodeOptions options, CancellationToken cancel)
    {
        var node = await SiteNode.StartAsync(Isolate(options), cancel).ConfigureAwait(false);
        await using (node.ConfigureAwait(false))
        {
            if (node.Damage is { } damage) throw new IOException($"The database is damaged. {damage}");
            using var http = new HttpClient { BaseAddress = node.Address };
            foreach (var page in new[] { "/", "/screens/start.json", "/v1/health" })
            {
                using var answer = await http.GetAsync(new Uri(page, UriKind.Relative), cancel).ConfigureAwait(false);
                if (!answer.IsSuccessStatusCode) throw new IOException($"The page {page} answers with {(int)answer.StatusCode}.");
            }
        }
    }

    /// <summary>The same site without cloud, tax authority, printers, tablets and backups, at an address that nobody knows.</summary>
    /// <param name="options">How it runs otherwise.</param>
    /// <returns>The other options.</returns>
    internal static SiteNodeOptions Isolate(SiteNodeOptions options) =>
        options with { Address = "http://127.0.0.1:0", Cloud = null, Connectors = [], Spooler = null, ReadNetworks = () => [], IsTrial = true };
}
