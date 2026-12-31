namespace Engine.Core.Licences;

/// <summary>Allows one computer to sell for one site, for a while. The online service signs it.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The site.</param>
/// <param name="ComputerKey">The public key of that computer. Only it has the private half, so a copy is worth nothing elsewhere. The ID of a node is not enough: it changes when a site goes live.</param>
/// <param name="Number">Grows with each renewal, so that an older licence never takes the place of a newer one.</param>
/// <param name="IssuedAt">When the online service signed it. Its clock is right.</param>
/// <param name="ValidUntil">From then on, nothing new can begin.</param>
public sealed record Licence(Guid BusinessId, Guid SiteId, string ComputerKey, long Number, DateTimeOffset IssuedAt, DateTimeOffset ValidUntil)
{
    /// <summary>How long before the end the staff are warned.</summary>
    public static readonly TimeSpan WarnBefore = TimeSpan.FromDays(7);

    /// <summary>Decides whether it still allows to sell.</summary>
    /// <param name="now">The time.</param>
    /// <returns>Valid, ending or ended.</returns>
    public LicenceState StateAt(DateTimeOffset now) =>
        now >= ValidUntil ? LicenceState.Ended : now >= ValidUntil - WarnBefore ? LicenceState.Ending : LicenceState.Valid;
}
