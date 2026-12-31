namespace Engine.Contracts.Security;

/// <summary>What a device needs before anyone is signed in.</summary>
/// <param name="BusinessName">The business.</param>
/// <param name="SiteName">The site.</param>
/// <param name="Language">The language of the labels.</param>
/// <param name="Labels">The words for the engine's names, in that language.</param>
/// <param name="Modules">The modules that are switched on.</param>
/// <param name="TaxCategories">The categories that have a tax rate. Every item needs one.</param>
/// <param name="Staff">Who can sign in.</param>
public sealed record SiteInfo(
    string BusinessName, string SiteName, string Language, IReadOnlyDictionary<string, string> Labels, IReadOnlyList<string> Modules,
    IReadOnlyList<string> TaxCategories, IReadOnlyList<StaffInfo> Staff)
{
    /// <summary>The parts of these modules and of the engine that are switched on.</summary>
    public IReadOnlyList<string> Parts { get; init; } = [];

    /// <summary>Whether the device that asks is a station, which has a cash drawer and takes payments.</summary>
    public bool IsStation { get; init; }

    /// <summary>Whether the staff can put a question to the owners now, because the site is connected to the internet.</summary>
    public bool CanAskOwners { get; init; }

    /// <summary>Whether the device that asks is a display, where nobody signs in.</summary>
    public bool IsDisplay { get; init; }
}
