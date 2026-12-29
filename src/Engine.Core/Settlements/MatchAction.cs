namespace Engine.Core.Settlements;

/// <summary>What a person can decide.</summary>
public enum MatchAction
{
    /// <summary>These two belong together.</summary>
    Match,

    /// <summary>These two do not belong together.</summary>
    Undo,

    /// <summary>This money has nothing to do with a sale.</summary>
    SetAside,

    /// <summary>It has, after all.</summary>
    BringBack,
}
