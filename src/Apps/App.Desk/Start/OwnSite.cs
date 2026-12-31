using System.Net.Sockets;
using App.Desk.Control;
using App.Site;
using App.Site.Logs;
using Microsoft.AspNetCore.Http;

namespace App.Desk.Start;

/// <summary>
/// The site on the computer of the app. If it already runs there, for example as a service, the app only connects. Otherwise the app runs
/// it inside itself. Two at the same time would fight over the records.
/// </summary>
/// <param name="options">How to run it.</param>
/// <param name="service">The service of this computer. If there is one, only that runs the site.</param>
public sealed class OwnSite(SiteNodeOptions options, ISiteService service) : ISiteControl, IAsyncDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);
    private RunningSite? _site;

    /// <summary>Where the app finds it.</summary>
    public Uri Address { get; } = FromThisComputer(options.Address);

    /// <summary>Whether it runs inside this program, so that it ends together with it.</summary>
    public bool IsInside => _site is not null;

    /// <inheritdoc/>
    public async Task StartAsync(CancellationToken cancel)
    {
        if (_site is { HasFailed: false }) return;
        await DisposeAsync().ConfigureAwait(false);

        // An invented business is never taken for the real one, and the other way round.
        if (!options.IsDemonstration)
        {
            if (await Task.Run(service.Read, cancel).ConfigureAwait(false) is { } state)
            {
                if (state == SiteState.Stopped) await Task.Run(service.TurnOn, cancel).ConfigureAwait(false);
                return;
            }

            if (await AnswersAsync(cancel).ConfigureAwait(false)) return;
        }

        // Away from the thread of the window, because looking through a large database takes a while.
        _site = await Task.Run(() => RunningSite.StartAsync(options, _ => { }, cancel), cancel).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<SiteState> ReadAsync(CancellationToken cancel)
    {
        if (_site is { } site) return site.HasFailed ? SiteState.Stopped : SiteState.Running;
        if (options.IsDemonstration) return SiteState.Stopped;
        if (await Task.Run(service.Read, cancel).ConfigureAwait(false) is { } state) return state;
        return await AnswersAsync(cancel).ConfigureAwait(false) ? SiteState.RunningElsewhere : SiteState.Stopped;
    }

    /// <inheritdoc/>
    public async Task StopAsync()
    {
        if (_site is null && !options.IsDemonstration) await Task.Run(service.TurnOff).ConfigureAwait(false);
        await Task.Run(() => DisposeAsync().AsTask()).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public IReadOnlyList<ReportedFault> ReadFaults(DateTimeOffset since, CancellationToken cancel)
    {
        try
        {
            return FaultReader.Read(Path.Combine(options.DataFolder, DataFolder.LogsName), since, cancel);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            return [];
        }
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
        catch (Exception problem) when (problem is HttpRequestException or SocketException or OperationCanceledException && !cancel.IsCancellationRequested)
        {
            return false;
        }
    }
}
