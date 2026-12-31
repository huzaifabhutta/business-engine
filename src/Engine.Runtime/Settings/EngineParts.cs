namespace Engine.Runtime.Settings;

/// <summary>What the engine itself can do, and not every business needs.</summary>
public static class EngineParts
{
    /// <summary>Customers can buy now and pay later.</summary>
    public const string Credit = "credit";

    /// <summary>Staff take payments away from the counter, and hold the cash until they hand it over.</summary>
    public const string Collecting = "collecting";

    /// <summary>All of them.</summary>
    public static IReadOnlyList<string> All { get; } = [Credit, Collecting];
}
