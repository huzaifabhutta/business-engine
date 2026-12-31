using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace App.Updates.Packages;

/// <summary>Checks and unpacks updates. The launcher trusts nobody else, not even the system that downloaded them.</summary>
/// <param name="publicKey">The key that belongs to the one that signs, or null if the program was built without one. Then it accepts nothing.</param>
/// <param name="kind">The kind of this computer.</param>
/// <param name="program">Which program this is (<see cref="ThisProgram.Name"/>).</param>
public sealed class PackageReader(string? publicKey, string kind, string program)
{
    /// <summary>Checks a package and unpacks it.</summary>
    /// <param name="package">What was package.</param>
    /// <param name="file">The file with the program.</param>
    /// <param name="current">The version that is used now. Only a newer one is accepted, because an old one can have known security problems.</param>
    /// <param name="folder">Where to put the program. It must not exist yet.</param>
    /// <exception cref="PackageException">It is not accepted. The message says why.</exception>
    public void Unpack(SignedPackage package, string file, string current, string folder)
    {
        ArgumentNullException.ThrowIfNull(package);
        var info = Check(package, current);

        // The same open file is checked and unpacked, and nobody can write to it in between.
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (!Convert.ToHexString(SHA256.HashData(stream)).Equals(info.Sha256, StringComparison.OrdinalIgnoreCase)) throw PackageException.Damaged();
        stream.Position = 0;
        try
        {
            // It refuses entries that would leave the folder.
            ZipFile.ExtractToDirectory(stream, folder);
        }
        catch (Exception problem) when (problem is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            throw new PackageException($"The update cannot be unpacked. {problem.Message}", problem);
        }
    }

    /// <summary>Checks who made a package and whether it fits, without its file.</summary>
    /// <param name="package">What was package.</param>
    /// <param name="current">The version that is used now.</param>
    /// <returns>What it says about itself. That can be trusted from here on.</returns>
    /// <exception cref="PackageException">It is not accepted. The message says why.</exception>
    public PackageInfo Check(SignedPackage package, string current)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (publicKey is null) throw new PackageException("This program was built without a key for updates.");
        if (!IsSigned(package, publicKey)) throw new PackageException("The update is not signed by us.");
        var info = package.ReadUnchecked();
        if (info.Program != program) throw new PackageException($"The update is for {info.Program}, and this is {program}.");
        if (info.Kind != kind) throw new PackageException($"The update is for {info.Kind}, and this computer has {kind}.");
        if (Version.Parse(info.Version) <= Version.Parse(current)) throw new PackageException($"The update has version {info.Version}, and {current} is already used.");
        return info;
    }

    private static bool IsSigned(SignedPackage package, string publicKey)
    {
        using var key = ECDsa.Create();
        key.ImportFromPem(publicKey);
        var signature = new byte[package.Signature.Length];
        return Convert.TryFromBase64String(package.Signature, signature, out var length)
            && key.VerifyData(Encoding.UTF8.GetBytes(package.Content), signature.AsSpan(0, length), HashAlgorithmName.SHA256);
    }
}
