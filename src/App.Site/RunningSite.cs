using App.Site.Demonstration;

namespace App.Site;

/// <summary>A site at work with everything that belongs to it. The program without a window and the Windows app start it in the same way.</summary>
internal sealed class RunningSite : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private Task _welcome = Task.CompletedTask;

    private RunningSite(SiteNode node) => Node = node;

    public SiteNode Node { get; }

    /// <summary>Starts it. An invented restaurant is made first if it was asked for.</summary>
    /// <param name="options">How to start.</param>
    /// <param name="report">Gets a line of text now and then.</param>
    /// <param name="cancel">Stops the start.</param>
    /// <exception cref="IOException">It cannot start here. The message says why.</exception>
    public static async Task<RunningSite> StartAsync(SiteNodeOptions options, Action<string> report, CancellationToken cancel)
    {
        var demo = options.IsDemonstration ? await Demonstration.Demonstration.PrepareAsync(options, report, cancel: cancel).ConfigureAwait(false) : null;
        var site = new RunningSite(await SiteNode.StartAsync(options, cancel).ConfigureAwait(false));
        if (site.Node.Damage is { } damage) report($"The database is damaged, so nothing can be sold. The address below shows what to do. {damage}");
        report($"Ready at {site.Node.Address}");
        if (site.Node.AddressForOthers is { } others) report($"Tablets and phones in the same network open {others}");
        if (demo is not null)
        {
            report($"Everything here is invented. The PIN of everyone is {DemoRestaurant.Pin}.");
            site._welcome = Demonstration.Demonstration.WelcomeDevicesAsync(site.Node, demo, site._stop.Token);
        }

        return site;
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _welcome.ConfigureAwait(false);
        await Node.DisposeAsync().ConfigureAwait(false);
        _stop.Dispose();
    }
}
