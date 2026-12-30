namespace App.Screens;

/// <summary>The site that a computer runs. Knowing these IDs allows nothing: a device must still be approved.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The site.</param>
/// <param name="NetworkAddress">What other devices open to connect. Null means that only this computer can.</param>
/// <param name="OnlineAddress">Where the online copy is, which guests reach with their phones. Null means that the site has none.</param>
public sealed record StartInfo(Guid BusinessId, Guid SiteId, string? NetworkAddress, string? OnlineAddress)
{
    /// <summary>Whether its sales are only tests.</summary>
    public bool IsTest { get; init; }

    /// <summary>Whether it closes in a moment. Then every screen goes to the other database.</summary>
    public bool IsClosing { get; init; }

    /// <summary>
    /// How far the port of the other database is from this one: from the real one to the test database, or back. It is the same at every
    /// address of the computer. Null if no other one is open.
    /// </summary>
    public int? OtherDatabase { get; init; }
}
