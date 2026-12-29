using App.Desk.Connection;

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

    /// <summary>The clock of this computer.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>The way to the site. Without a proxy, because it is in the same building.</summary>
    internal Func<HttpMessageHandler> CreateNetwork { get; init; } = () => new SocketsHttpHandler { UseProxy = false };

    /// <summary>How long to wait.</summary>
    internal ClientTimes Times { get; init; } = new();
}
