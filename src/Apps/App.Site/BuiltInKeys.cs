using System.Reflection;

namespace App.Site;

/// <summary>What was built into this program and cannot be changed by a setting.</summary>
internal static class BuiltInKeys
{
    /// <summary>The public keys of the online service for licences. Empty if the program was built without any.</summary>
    public static IReadOnlyList<string> Licences { get; } = Read();

    /// <summary>Where the online service is, or null if this program was built without one.</summary>
    public static Uri? OnlineService { get; } =
        typeof(BuiltInKeys).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == nameof(OnlineService))?.Value is { } address ? new Uri(address) : null;

    private static string[] Read()
    {
        using var stream = typeof(BuiltInKeys).Assembly.GetManifestResourceStream("licence-keys.txt");
        if (stream is null) return [];
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
