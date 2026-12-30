namespace App.Desk.Control;

/// <summary>What the sign beside the clock says without a word.</summary>
public enum SignLevel
{
    /// <summary>Nobody knows yet, or it is just starting or stopping.</summary>
    Unknown,

    /// <summary>Everything works.</summary>
    Good,

    /// <summary>Something needs somebody.</summary>
    Attention,

    /// <summary>The server does not run.</summary>
    Stopped,
}
