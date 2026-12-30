namespace Engine.Runtime.Settings;

/// <summary>What the engine itself can do, and not every business needs.</summary>
public static class EngineParts
{
    /// <summary>Customers can buy now and pay later.</summary>
    public const string Credit = "credit";

    /// <summary>All of them.</summary>
    public static IReadOnlyList<string> All { get; } = [Credit];
}
