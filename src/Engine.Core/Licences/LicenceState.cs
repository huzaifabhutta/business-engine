namespace Engine.Core.Licences;

/// <summary>Whether a site may begin something new.</summary>
public enum LicenceState
{
    /// <summary>This program asks for none, or the site is only testing.</summary>
    NotNeeded,

    /// <summary>Everything is as it should be.</summary>
    Valid,

    /// <summary>It ends within days, because nothing renewed it.</summary>
    Ending,

    /// <summary>It has ended. What was begun can still be finished.</summary>
    Ended,

    /// <summary>There is none, or it is not for this computer.</summary>
    Missing,
}
