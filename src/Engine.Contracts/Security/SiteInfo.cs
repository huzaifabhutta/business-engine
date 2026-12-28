namespace Engine.Contracts.Security;

/// <summary>What a device needs before anyone is signed in.</summary>
/// <param name="BusinessName">The business.</param>
/// <param name="SiteName">The site.</param>
/// <param name="Language">The language of the site.</param>
/// <param name="Labels">The words for the engine's names, in that language.</param>
/// <param name="Modules">The modules that are switched on.</param>
/// <param name="Staff">Who can sign in.</param>
public sealed record SiteInfo(
    string BusinessName, string SiteName, string Language, IReadOnlyDictionary<string, string> Labels, IReadOnlyList<string> Modules,
    IReadOnlyList<StaffInfo> Staff);
