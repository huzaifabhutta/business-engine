using System.Security.Cryptography;
using System.Text;
using Engine.Contracts.Security;
using Engine.Runtime.Security;

namespace Engine.Storage.Backups;

/// <summary>Opens the backups of a site. It is short enough to be written on paper, and too long to be guessed.</summary>
public sealed class RecoveryKey
{
    private const int Groups = 5;
    private const int GroupLength = 5;
    private readonly string _code;

    private RecoveryKey(string code) => _code = code;

    /// <summary>The key as people write it down.</summary>
    public SecretText Text => new(string.Join('-', _code.Chunk(GroupLength).Select(g => new string(g))));

    /// <summary>Makes a new key.</summary>
    /// <param name="secrets">Gives chance.</param>
    /// <returns>A key that nobody can guess.</returns>
    public static RecoveryKey Create(ISecretSource secrets) => new(ReadableCode.From(secrets.Create(Groups * GroupLength)));

    /// <summary>Reads what someone typed. Small letters, spaces and lines between the groups do not matter.</summary>
    /// <param name="typed">The text.</param>
    /// <returns>The key, or null if it cannot be one.</returns>
    public static RecoveryKey? Read(string? typed)
    {
        var code = string.Concat((typed ?? string.Empty).Where(c => c != '-' && !char.IsWhiteSpace(c))).ToUpperInvariant();
        return code.Length == Groups * GroupLength && ReadableCode.IsMatch(code) ? new RecoveryKey(code) : null;
    }

    /// <summary>Makes the key of one file. No two files have the same.</summary>
    internal AesGcm CreateCipher(byte[] salt) => new(
        HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.ASCII.GetBytes(_code), 32, salt, "engine backup 1"u8.ToArray()), BackupFile.TagLength);
}
