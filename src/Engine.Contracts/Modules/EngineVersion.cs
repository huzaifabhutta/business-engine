namespace Engine.Contracts.Modules;

/// <summary>Counts up when a change to the contracts could break a module.</summary>
public static class EngineVersion
{
    /// <summary>The version of this engine. A module writes numbers instead, because it cannot know later versions.</summary>
    public static int Current => 1;
}
