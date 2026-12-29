namespace App.Cloud.Releases;

/// <summary>Who may get which version.</summary>
/// <param name="Offers">Each version that is offered. The others are only kept.</param>
internal sealed record ReleaseList(IReadOnlyDictionary<string, Offer> Offers)
{
    public static ReleaseList Empty { get; } = new(new Dictionary<string, Offer>());
}

/// <summary>Who may get a version.</summary>
/// <param name="ToEveryone">Whether all sites may.</param>
/// <param name="Sites">The sites that may get it before all others.</param>
internal sealed record Offer(bool ToEveryone, IReadOnlyList<Guid> Sites)
{
    public bool Includes(Guid site) => ToEveryone || Sites.Contains(site);
}
