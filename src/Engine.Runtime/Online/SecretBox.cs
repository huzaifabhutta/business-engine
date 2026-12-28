using System.Security.Cryptography;
using System.Text;
using Engine.Contracts.Security;
using Engine.Runtime.Security;

namespace Engine.Runtime.Online;

/// <summary>Encrypts secrets that must be read again, with a key that is not in the database. Whoever steals only the database cannot use them.</summary>
public sealed class SecretBox
{
    private const int NonceLength = 12;
    private const int TagLength = 16;
    private readonly byte[] _key;
    private readonly ISecretSource _secrets;

    /// <summary>Uses one key for everything.</summary>
    /// <param name="key">64 digits from 0 to F.</param>
    /// <param name="secrets">Gives chance.</param>
    /// <exception cref="ArgumentException">The key has another form.</exception>
    public SecretBox(SecretText key, ISecretSource secrets)
    {
        if (key.Reveal() is not { Length: 64 } text || !text.All(char.IsAsciiHexDigit)) throw new ArgumentException("The key must have 64 digits from 0 to F.", nameof(key));
        (_key, _secrets) = (Convert.FromHexString(text), secrets);
    }

    /// <summary>Encrypts a secret of one person.</summary>
    /// <param name="secret">The secret.</param>
    /// <param name="userId">Whose it is. It cannot be opened for someone else.</param>
    /// <returns>The text that is stored.</returns>
    public string Seal(SecretText secret, Guid userId)
    {
        var plain = Encoding.UTF8.GetBytes(secret.Reveal());
        var sealedText = new byte[NonceLength + plain.Length + TagLength];
        _secrets.Create(NonceLength).CopyTo(sealedText, 0);
        using var cipher = new AesGcm(_key, TagLength);
        cipher.Encrypt(
            sealedText.AsSpan(0, NonceLength), plain, sealedText.AsSpan(NonceLength, plain.Length), sealedText.AsSpan(NonceLength + plain.Length),
            userId.ToByteArray());
        return Convert.ToHexString(sealedText);
    }

    /// <summary>Decrypts a secret.</summary>
    /// <param name="stored">The stored text.</param>
    /// <param name="userId">Whose it is.</param>
    /// <returns>The secret.</returns>
    /// <exception cref="CryptographicException">The key is another one, or the text was changed.</exception>
    public SecretText Open(string stored, Guid userId)
    {
        var bytes = Convert.FromHexString(stored);
        var plain = new byte[bytes.Length - NonceLength - TagLength];
        using var cipher = new AesGcm(_key, TagLength);
        cipher.Decrypt(bytes.AsSpan(0, NonceLength), bytes.AsSpan(NonceLength, plain.Length), bytes.AsSpan(NonceLength + plain.Length), plain, userId.ToByteArray());
        return new SecretText(Encoding.UTF8.GetString(plain));
    }
}
