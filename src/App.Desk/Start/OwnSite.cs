using App.Site;
using Microsoft.AspNetCore.Http;

namespace App.Desk.Start;

/// <summary>
/// The site on the computer of the app. If it already runs there, for example as a service, the app only connects. Otherwise the app runs
/// it inside itself. Two at the same time would fight over the records.
/// </summary>
/// <param name="options">How to run it.</param>
/// <param name="hasService">Whether a service of this computer runs it, also if that is not ready yet.</param>
public sealed class OwnSite(SiteNodeOptions options, Func<bool> hasService) : IAsyncDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);
    private RunningSite? _site;

    /// <summary>Where the app finds it.</summary>
    public Uri Address { get; } = FromThisComputer(options.Address);

    /// <summary>Whether it runs inside this program, so that it ends together with it.</summary>
    public bool IsInside => _site is not null;

    /// <summary>Starts it if nobody else does.</summary>
    /// <param name="cancel">Stops the start.</param>
    /// <returns>A task that ends when it answers, or when somebody else has to start it.</returns>
    /// <exception cref="IOException">It cannot start here. The message says why.</exception>
    public async Task StartAsync(CancellationToken cancel)
    {
        if (_site is not null) return;

        // An invented restaurant is never taken for the real one, and the other way round.
        if (!options.IsDemonstration && (hasService() || await AnswersAsync(cancel).ConfigureAwait(false))) return;

        // Away from the thread of the window, because looking through a large database takes a while.
        _site = await Task.Run(() => RunningSite.StartAsync(options, _ => { }, cancel), cancel).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_site is not { } site) return;
        _site = null;
        await site.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>A site that listens for the whole network also listens here.</summary>
    private static Uri FromThisComputer(string address)
    {
        var listening = BindingAddress.Parse(address);
        var host = listening.Host is "0.0.0.0" or "[::]" or "*" or "+" or "localhost" ? "127.0.0.1" : listening.Host;
        return new Uri($"{listening.Scheme}://{host}:{listening.Port}");
    }

    private async Task<bool> AnswersAsync(CancellationToken cancel)
    {
        using var network = new HttpClient(new SocketsHttpHandler { UseProxy = false }) { Timeout = Patience };
        try
        {
            // Also a damaged site answers in this way. Something else at the same address does not.
            using var answer = await network.GetAsync(new Uri(Address, "/screens/start.json"), cancel).ConfigureAwait(false);
            return answer.Content.Headers.ContentType?.MediaType == "application/json";
        }
        catch (Exception problem) when (problem is HttpRequestException or OperationCanceledException && !cancel.IsCancellationRequested)
        {
            return false;
        }
    }
}
