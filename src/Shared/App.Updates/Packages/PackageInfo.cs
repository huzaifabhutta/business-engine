namespace App.Updates.Packages;

/// <summary>What is signed about a package, so that nothing of it can be changed.</summary>
/// <param name="Version">The version, for example "1.2.0".</param>
/// <param name="Kind">The kind of computer it is for: "x64" or "arm64".</param>
/// <param name="Size">The size of the file in bytes.</param>
/// <param name="Sha256">The fingerprint of the file.</param>
public sealed record PackageInfo(string Version, string Kind, long Size, string Sha256)
{
    /// <summary>The name of the file with the program.</summary>
    /// <returns>A name without a folder.</returns>
    public string FileName() => $"BusinessEngine-{Version}-{Kind}.zip";
}
