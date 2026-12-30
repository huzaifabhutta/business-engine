using Engine.Core.Refusals;
using Engine.Core.Taxes;

namespace Engine.Runtime.Settings;

/// <summary>How a site sends its invoices to the tax authority.</summary>
/// <param name="Mode">Whether the numbers below are for trying out or for real sales. Must be the mode of the site.</param>
/// <param name="Registrations">The number that the authority gave to each station, by station code.</param>
/// <param name="Classifications">The authority's code for each tax category.</param>
public sealed record TaxSubmission(
    OperatingMode Mode, IReadOnlyDictionary<string, string> Registrations, IReadOnlyDictionary<string, string> Classifications)
{
    /// <summary>The numbers that were used while the site was testing. Its test records are in another database, so it is written down here.</summary>
    public IReadOnlyList<string> Tested { get; init; } = [];

    /// <summary>For a test database whose invoices go nowhere. Its receipts say that they are a test, and need no number.</summary>
    public static TaxSubmission ForTestsAlone { get; } = new(OperatingMode.Test, new Dictionary<string, string>(), new Dictionary<string, string>());

    /// <summary>
    /// Whether an owner decided to sell without sending invoices. It is written down, because a site that lost its numbers must never be taken
    /// for one that needs none.
    /// </summary>
    public bool IsWithoutAuthority { get; init; }

    /// <summary>Whether no invoice waits for a number: nothing was entered for testing, or real sales are made without an authority.</summary>
    public bool IsEmpty => IsWithoutAuthority || (Mode == OperatingMode.Test && Registrations.Count == 0 && Classifications.Count == 0);

    /// <summary>Compares every number and code.</summary>
    /// <param name="other">Another connection, or null.</param>
    /// <returns>True if invoices would go out in the same way.</returns>
    internal bool IsSameAs(TaxSubmission? other) =>
        other is not null && Mode == other.Mode && AreSame(Registrations, other.Registrations) && AreSame(Classifications, other.Classifications);

    /// <summary>Refuses what could send a real sale to a trial connection, or the other way round.</summary>
    /// <param name="mode">The mode of the site.</param>
    internal void Check(OperatingMode mode)
    {
        if (Mode != mode)
            throw new RefusedException("settings.tax-mode-mixed", "The connection to the tax authority and the site must both be for testing, or both be real.");
        foreach (var station in Registrations.Keys) SiteSettings.CheckCode(station);
        if (Registrations.Values.Concat(Classifications.Values).Any(string.IsNullOrWhiteSpace))
            throw new RefusedException("settings.tax-number-missing", "A number or code for the tax authority is empty.");
    }

    private static bool AreSame(IReadOnlyDictionary<string, string> one, IReadOnlyDictionary<string, string> other) =>
        one.Count == other.Count && one.All(o => other.GetValueOrDefault(o.Key) == o.Value);
}
