using App.Desk.Connection;
using App.Desk.Control;

namespace App.Desk;

/// <summary>What the app needs from the computer it runs on.</summary>
/// <param name="Address">Where the site listens.</param>
/// <param name="Store">Remembers things.</param>
public sealed record DeskOptions(Uri Address, IDeskStore Store)
{
    /// <summary>Opens a page in the browser, for what this app does not show itself.</summary>
    public Action<Uri> OpenPage { get; init; } = _ => { };

    /// <summary>Hears of a fault that should not happen, so that it is written down.</summary>
    public Action<Exception> Failed { get; init; } = _ => { };

    /// <summary>Runs before the app looks for the site, for example to start it. An <see cref="IOException"/> says why that is not possible.</summary>
    public Func<CancellationToken, Task> Prepare { get; init; } = _ => Task.CompletedTask;

    /// <summary>Starts and stops the system of this computer, or null if it is on another one.</summary>
    public ISiteControl? Control { get; init; }

    /// <summary>Whether other devices lose the site when this app ends.</summary>
    public Func<bool> HoldsSite { get; init; } = () => false;

    /// <summary>Whether an update was installed since this app was opened.</summary>
    public Func<bool> IsOutdated { get; init; } = () => false;

    /// <summary>Closes this app and opens the new version.</summary>
    public Action StartAgain { get; init; } = () => { };

    /// <summary>The kinds of business that it has screens for.</summary>
    public IReadOnlyList<DeskBusiness> Businesses { get; init; } = [];

    /// <summary>The clock of this computer.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>The way to the site. Without a proxy, because it is in the same building.</summary>
    internal Func<HttpMessageHandler> CreateNetwork { get; init; } = () => new SocketsHttpHandler { UseProxy = false };

    /// <summary>How long to wait.</summary>
    internal ClientTimes Times { get; init; } = new();
}
