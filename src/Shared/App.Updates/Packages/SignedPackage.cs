using System.Text.Json;
using App.Updates.Programs;

namespace App.Updates.Packages;

/// <summary>The small file beside a package. Whoever has the public key can check who made it.</summary>
/// <param name="Content">A <see cref="PackageInfo"/> as text, exactly as it was signed.</param>
/// <param name="Signature">The signature of that text.</param>
public sealed record SignedPackage(string Content, string Signature)
{
    /// <summary>Reads the text of the file.</summary>
    /// <param name="text">The text.</param>
    /// <returns>What it says. Nothing is checked yet.</returns>
    /// <exception cref="PackageException">It is something else.</exception>
    public static SignedPackage Parse(string text) =>
        Read(() => JsonSerializer.Deserialize(text, UpdateJson.Default.SignedPackage)) is { Content: not null, Signature: not null } signed ? signed : throw PackageException.Damaged();

    /// <summary>What the package says about itself, whoever made it.</summary>
    /// <returns>Version, kind, size and fingerprint.</returns>
    /// <exception cref="PackageException">Something is missing.</exception>
    public PackageInfo ReadUnchecked() =>
        Read(() => JsonSerializer.Deserialize(Content, UpdateJson.Default.PackageInfo)) is { Kind: not null, Sha256: not null, Program.Length: > 0 } info && info.Program.All(char.IsAsciiLetter)
            && System.Version.TryParse(info.Version, out var version) && $"{version.Major}.{version.Minor}.{version.Build}" == info.Version ? info : throw PackageException.Damaged();

    /// <summary>The text of the file.</summary>
    /// <returns>JSON.</returns>
    public string Write() => JsonSerializer.Serialize(this, UpdateJson.Default.SignedPackage);

    private static T? Read<T>(Func<T?> read)
        where T : class
    {
        try
        {
            return read();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
