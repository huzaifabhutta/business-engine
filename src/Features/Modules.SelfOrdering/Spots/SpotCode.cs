using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;

namespace Modules.SelfOrdering.Spots;

/// <summary>What a guest scans: which spot of which site it is, with a signature. The address alone proves nothing, because anyone could write it.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The site.</param>
/// <param name="SpotId">The spot.</param>
public sealed record SpotCode(Guid BusinessId, Guid SiteId, Guid SpotId)
{
    private const int IdLength = 16;
    private const int AddressLength = 3 * IdLength;

    /// <summary>Half of a full signature. Nobody can try out so many, and the squares of the printed code stay large.</summary>
    private const int SignatureLength = 16;

    private const int TextLength = 86;

    /// <summary>Reads where a code leads, to know which site to ask. Only that site can say whether the code is right.</summary>
    /// <param name="text">What was scanned.</param>
    /// <param name="code">Where it leads.</param>
    /// <returns>False if it is no code.</returns>
    public static bool TryRead(string? text, [NotNullWhen(true)] out SpotCode? code)
    {
        code = null;
        if (text?.Length != TextLength || !Base64Url.IsValid(text)) return false;
        var bytes = Base64Url.DecodeFromChars(text);
        code = new SpotCode(ReadId(0), ReadId(1), ReadId(2));
        return true;

        Guid ReadId(int index) => new(bytes.AsSpan(index * IdLength, IdLength), bigEndian: true);
    }

    /// <summary>Writes the code with its signature.</summary>
    internal string Sign(byte[] key)
    {
        var bytes = new byte[AddressLength + SignatureLength];
        BusinessId.TryWriteBytes(bytes, bigEndian: true, out _);
        SiteId.TryWriteBytes(bytes.AsSpan(IdLength), bigEndian: true, out _);
        SpotId.TryWriteBytes(bytes.AsSpan(2 * IdLength), bigEndian: true, out _);
        HMACSHA256.HashData(key, bytes.AsSpan(0, AddressLength)).AsSpan(0, SignatureLength).CopyTo(bytes.AsSpan(AddressLength));
        return Base64Url.EncodeToString(bytes);
    }

    /// <summary>Whether a text is this code, signed with the key. It takes the same time for every wrong one.</summary>
    internal bool Matches(string text, byte[] key) =>
        CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(text), System.Text.Encoding.UTF8.GetBytes(Sign(key)));
}
