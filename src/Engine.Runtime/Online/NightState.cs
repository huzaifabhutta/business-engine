namespace Engine.Runtime.Online;

/// <summary>Whether the figures of a day are final.</summary>
public enum NightState
{
    /// <summary>The closing arrived, or the site was not open that day. Nothing can change any more.</summary>
    Complete,

    /// <summary>The day is still going on, and the site is connected.</summary>
    DayOpen,

    /// <summary>The day is over, but nobody has counted the cash.</summary>
    NotClosed,

    /// <summary>The site has not reached the cloud since, so records may be missing.</summary>
    Silent,

    /// <summary>The site is connected, but has not sent everything yet.</summary>
    Sending,

    /// <summary>The site and the cloud were compared and do not have the same records.</summary>
    Differences,

    /// <summary>The site has never sent anything.</summary>
    NeverSent,
}
