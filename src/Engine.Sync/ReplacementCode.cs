using Engine.Contracts.Security;
using Engine.Runtime.Security;

namespace Engine.Sync;

/// <summary>What support gives to a computer that replaces another one: which site it is, and its new key.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The site.</param>
/// <param name="Key">The key of the site.</param>
public sealed record ReplacementCode(Guid BusinessId, Guid SiteId, SecretText Key)
{
    /// <summary>Everything as one text to copy.</summary>
    public SecretText Text => new($"{BusinessId:N}.{SiteId:N}.{Key.Reveal()}");

    /// <summary>Reads what a person pasted.</summary>
    /// <param name="typed">The text.</param>
    /// <returns>The code, or null if it is none.</returns>
    public static ReplacementCode? Read(string? typed) =>
        typed?.Trim().Split('.') is [var business, var site, { Length: >= LongSecret.MinimumLength } key]
        && Guid.TryParseExact(business, "N", out var businessId) && Guid.TryParseExact(site, "N", out var siteId)
            ? new ReplacementCode(businessId, siteId, new SecretText(key)) : null;
}
