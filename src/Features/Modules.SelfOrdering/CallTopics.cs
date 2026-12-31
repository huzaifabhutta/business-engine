namespace Modules.SelfOrdering;

/// <summary>What guests can call the staff for.</summary>
public static class CallTopics
{
    /// <summary>Somebody should come.</summary>
    public const string Staff = "staff";

    /// <summary>They want to pay.</summary>
    public const string Bill = "bill";

    /// <summary>Too many orders wait at a place, so it takes no more until the staff allow it. No guest can call for this.</summary>
    public const string Paused = "paused";

    /// <summary>All that a guest can call for.</summary>
    public static IReadOnlyList<string> All { get; } = [Staff, Bill];
}
