namespace Modules.SelfOrdering;

/// <summary>What guests can call the staff for.</summary>
public static class CallTopics
{
    /// <summary>Somebody should come.</summary>
    public const string Staff = "staff";

    /// <summary>They want to pay.</summary>
    public const string Bill = "bill";

    /// <summary>All of them.</summary>
    public static IReadOnlyList<string> All { get; } = [Staff, Bill];
}
