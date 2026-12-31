using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using App.Updates;
using App.Updates.Packages;

namespace App.Release;

/// <summary>Makes the packages that <see cref="PackageReader"/> accepts.</summary>
internal static class PackageWriter
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Makes a new pair of keys. An existing key is never replaced, because installed programs only trust that one.</summary>
    /// <exception cref="IOException">There is a key already.</exception>
    public static void CreateKey(string privateFile, string publicFile)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using (var writer = new StreamWriter(privateFile, options)) writer.WriteLine(key.ExportPkcs8PrivateKeyPem());
        File.WriteAllText(publicFile, $"{key.ExportSubjectPublicKeyInfoPem()}\n");
    }

    /// <summary>Packs a folder and signs it.</summary>
    /// <returns>The file with the program. What was signed is beside it, with the ending ".json".</returns>
    public static string Pack(string folder, string version, string kind, string privateFile, string target, string program = ThisProgram.First, CompressionLevel level = CompressionLevel.SmallestSize)
    {
        Directory.CreateDirectory(target);
        var unfinished = Path.Combine(target, $"{program}-{version}-{kind}.unfinished");
        File.Delete(unfinished);
        ZipFile.CreateFromDirectory(folder, unfinished, level, includeBaseDirectory: false);
        PackageInfo info;
        using (var stream = File.OpenRead(unfinished)) info = new PackageInfo(version, kind, stream.Length, Convert.ToHexString(SHA256.HashData(stream)), program);
        var file = Path.Combine(target, info.FileName());
        File.Move(unfinished, file, overwrite: true);
        File.WriteAllText(Path.ChangeExtension(file, ".json"), Sign(info, File.ReadAllText(privateFile)).Write());
        return file;
    }

    public static SignedPackage Sign(PackageInfo info, string privateKey)
    {
        using var key = ECDsa.Create();
        key.ImportFromPem(privateKey);
        var content = JsonSerializer.Serialize(info, Json);
        return new SignedPackage(content, Convert.ToBase64String(key.SignData(Encoding.UTF8.GetBytes(content), HashAlgorithmName.SHA256)));
    }
}
