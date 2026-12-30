using System.Reflection;

namespace App.Screens;

/// <summary>The page files inside a program library.</summary>
/// <param name="library">The library.</param>
internal sealed class EmbeddedPages(Assembly library)
{
    private const string Folder = "Pages/";

    /// <summary>Their names, with a / between folders.</summary>
    public IReadOnlyList<string> Files { get; } =
        [.. library.GetManifestResourceNames().Select(Clean).Where(n => n.StartsWith(Folder, StringComparison.Ordinal)).Select(n => n[Folder.Length..]).Order(StringComparer.Ordinal)];

    /// <summary>Reads one file.</summary>
    /// <param name="file">Its name.</param>
    /// <returns>What is in it.</returns>
    public byte[] Read(string file)
    {
        var name = library.GetManifestResourceNames().Single(n => Clean(n) == Folder + file);
        using var stream = library.GetManifestResourceStream(name)!;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    // Built on Windows, folders are separated in the other way.
    private static string Clean(string name) => name.Replace('\\', '/');
}
