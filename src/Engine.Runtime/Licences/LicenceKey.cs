using System.Security.Cryptography;
using System.Text.Json;
using Engine.Core.Licences;
using Engine.Runtime.Json;

namespace Engine.Runtime.Licences;

/// <summary>Signs licences. Only the online service has one.</summary>
public sealed class LicenceKey : IDisposable
{
    private readonly ECDsa _key;

    private LicenceKey(ECDsa key) => _key = key;

    /// <summary>What the programs have to know to check a licence of this key.</summary>
    public string PublicKey => Convert.ToBase64String(_key.ExportSubjectPublicKeyInfo());

    /// <summary>The private half, to be kept as a secret.</summary>
    public string PrivateKey => Convert.ToBase64String(_key.ExportPkcs8PrivateKey());

    /// <summary>Makes a new one.</summary>
    /// <returns>The key.</returns>
    public static LicenceKey Create() => new(ECDsa.Create(ECCurve.NamedCurves.nistP256));

    /// <summary>Reads one that was kept.</summary>
    /// <param name="privateKey">What <see cref="PrivateKey"/> returned.</param>
    /// <returns>The key.</returns>
    /// <exception cref="CryptographicException">The text is no such key.</exception>
    public static LicenceKey Read(string privateKey)
    {
        var key = ECDsa.Create();
        try
        {
            key.ImportPkcs8PrivateKey(Convert.FromBase64String(privateKey.Trim()), out _);
            return new LicenceKey(key);
        }
        catch (Exception problem) when (problem is FormatException or CryptographicException)
        {
            key.Dispose();
            throw new CryptographicException("This is no key for licences.", problem);
        }
    }

    /// <summary>Signs a licence.</summary>
    /// <param name="licence">What it allows.</param>
    /// <returns>One line of text.</returns>
    public string Sign(Licence licence)
    {
        var content = JsonSerializer.SerializeToUtf8Bytes(licence, EngineJson.Options);
        return $"{Convert.ToBase64String(content)}.{Convert.ToBase64String(_key.SignData(content, HashAlgorithmName.SHA256))}";
    }

    /// <inheritdoc/>
    public void Dispose() => _key.Dispose();
}
