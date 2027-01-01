using App.DemoKit;
using App.Site.Demonstration;
using Microsoft.AspNetCore.Http;

namespace App.Site;

/// <summary>A site at work with everything that belongs to it. The program without a window and the Windows app start it in the same way.</summary>
internal sealed class RunningSite : IAsyncDisposable
{
    private const int Tries = 10;
    private static readonly TimeSpan BetweenTries = TimeSpan.FromMilliseconds(500);
    private readonly CancellationTokenSource _stop = new();
    private Task _welcome = Task.CompletedTask;

    private readonly SiteNodeOptions _options;
    private readonly Action<string> _report;
    private Task _work = Task.CompletedTask;
    private TaskCompletionSource _renewed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private RunningSite(SiteNode node, SiteNodeOptions options, Action<string> report) => (Node, _options, _report) = (node, options, report);

    /// <summary>The node. After the site went live, it is another one at the same address.</summary>
    public SiteNode Node { get; private set; }

    /// <summary>Whether it stopped because it could not start again after going live.</summary>
    public bool HasFailed => _renewed.Task.IsFaulted;

    /// <summary>Starts it. An invented business is made first if it was asked for.</summary>
    /// <param name="options">How to start.</param>
    /// <param name="report">Gets a line of text now and then.</param>
    /// <param name="cancel">Stops the start.</param>
    /// <exception cref="IOException">It cannot start here. The message says why.</exception>
    public static async Task<RunningSite> StartAsync(SiteNodeOptions options, Action<string> report, CancellationToken cancel)
    {
        var demo = options.IsDemonstration ? await DemoMaker.PrepareAsync(options, report, cancel: cancel).ConfigureAwait(false) : null;
        var site = new RunningSite(await SiteNode.StartAsync(options, cancel).ConfigureAwait(false), options, report);
        if (site.Node.Damage is { } damage) report($"The database is damaged, so nothing can be sold. The address below shows what to do. {damage}");
        report($"Ready at {site.Node.Address}");
        if (site.Node.AddressForOthers is { } others) report($"Tablets and phones in the same network open {others}");
        if (demo is not null)
        {
            report($"Everything here is invented. The PIN of everyone is {DemoSite.Pin}.");
            site._welcome = DemoMaker.WelcomeDevicesAsync(site.Node, demo, site._stop.Token);
        }

        site._work = site.RenewAsync();
        return site;
    }

    /// <summary>Waits until someone stops the program, or the launcher should install an update.</summary>
    /// <returns>Whether it is for an update.</returns>
    /// <exception cref="IOException">The site went live and could not start again. The next start of the program goes on from there.</exception>
    public async Task<bool> WaitForStopAsync()
    {
        while (true)
        {
            var renewed = _renewed.Task;
            var node = Node;
            var update = node.UpdateReady ?? Task.Delay(Timeout.Infinite);
            var first = await Task.WhenAny(node.LiveReady, node.WaitForStopAsync(), update).ConfigureAwait(false);
            if (!node.LiveReady.IsCompleted) return first == update;
            await renewed.ConfigureAwait(false);
        }
    }

    /// <summary>Starts the node again when an owner went live.</summary>
    private async Task RenewAsync()
    {
        while (await Task.WhenAny(Node.LiveReady, Task.Delay(Timeout.Infinite, _stop.Token)).ConfigureAwait(false) == Node.LiveReady)
        {
            // The same port, also if any free one was fine at the first start.
            var options = BindingAddress.Parse(_options.Address).Port == 0 ? _options with { Address = Node.Address.ToString() } : _options;
            await Node.DisposeAsync().ConfigureAwait(false);
            var before = _renewed;
            try
            {
                Node = await StartAgainAsync(options).ConfigureAwait(false);
                _renewed = new(TaskCreationOptions.RunContinuationsAsynchronously);
                before.SetResult();
                _report($"This computer works with other records now. Ready at {Node.Address}");
            }
            catch (Exception problem)
            {
                before.SetException(problem);
                return;
            }
        }
    }

    /// <summary>Another program, such as one that looks for viruses, may still have one of the files open for a moment.</summary>
    private static async Task<SiteNode> StartAgainAsync(SiteNodeOptions options)
    {
        for (var tries = 1; ; tries++)
        {
            try
            {
                return await SiteNode.StartAsync(options, CancellationToken.None).ConfigureAwait(false);
            }
            catch (IOException) when (tries < Tries)
            {
                await Task.Delay(BetweenTries).ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _welcome.ConfigureAwait(false);
        await _work.ConfigureAwait(false);
        await Node.DisposeAsync().ConfigureAwait(false);
        _stop.Dispose();
    }
}
