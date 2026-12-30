namespace Engine.Contracts.Findings;

/// <summary>How an owner should read a finding.</summary>
public enum FindingTone
{
    /// <summary>This works.</summary>
    Good,

    /// <summary>This does not work.</summary>
    Bad,

    /// <summary>Worth knowing, or worth asking about. It can have good reasons.</summary>
    Notice,
}
