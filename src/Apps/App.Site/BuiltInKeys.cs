namespace App.Site;

/// <summary>What was built into this program and cannot be changed by a setting.</summary>
internal static class BuiltInKeys
{
    /// <summary>The public keys of the online service for licences. Empty if the program was built without any.</summary>
    public static IReadOnlyList<string> Licences { get; } = Read();

    private static string[] Read()
    {
        using var stream = typeof(BuiltInKeys).Assembly.GetManifestResourceStream("licence-keys.txt");
        if (stream is null) return [];
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
