using Engine.Core.Licences;

namespace Engine.Runtime.Licences;

/// <summary>How it is with the licence of a site.</summary>
/// <param name="State">Whether something new may begin.</param>
/// <param name="ValidUntil">When it ends, or null if there is none that counts.</param>
/// <param name="Problem">The code of why it does not count, or null.</param>
public sealed record LicenceCondition(LicenceState State, DateTimeOffset? ValidUntil, string? Problem)
{
    /// <summary>Whether something new may begin.</summary>
    public bool MayBegin => State is not (LicenceState.Ended or LicenceState.Missing);
}
