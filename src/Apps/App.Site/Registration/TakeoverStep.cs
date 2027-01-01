namespace App.Site.Registration;

/// <summary>The steps of a computer that takes the place of another one.</summary>
public enum TakeoverStep
{
    /// <summary>It does not take the place of any.</summary>
    None,

    /// <summary>The key was right. The owner has to choose a new PIN, because none ever leaves a computer.</summary>
    WaitsForPin,

    /// <summary>The records are on their way.</summary>
    Downloading,

    /// <summary>All are here, and the program starts again with them.</summary>
    Complete,
}
