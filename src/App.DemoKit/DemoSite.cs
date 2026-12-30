namespace App.DemoKit;

/// <summary>The IDs of an invented business. They are kept in its folder, to find it again after a restart.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The site.</param>
/// <param name="CounterId">The first device, which sold everything until now.</param>
/// <param name="OwnerId">The owner.</param>
/// <param name="Today">The business day that was open when it was made.</param>
public sealed record DemoSite(Guid BusinessId, Guid SiteId, Guid CounterId, Guid OwnerId, DateOnly Today)
{
    /// <summary>The PIN of everyone in a demonstration.</summary>
    public const string Pin = "2468";
}
