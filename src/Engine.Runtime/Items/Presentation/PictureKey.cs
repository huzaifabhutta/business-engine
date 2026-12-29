using System.Buffers.Text;
using System.Security.Cryptography;

namespace Engine.Runtime.Items.Presentation;

/// <summary>
/// Finds a picture without any account. It has the business, the item and a part of the hash of the picture. So another picture always has another key,
/// a browser can keep what it once loaded, and nobody finds a picture whose key was not given to them.
/// </summary>
/// <param name="BusinessId">The business.</param>
/// <param name="ItemId">The item.</param>
/// <param name="Text">The whole key, as it stands in an address.</param>
public sealed record PictureKey(Guid BusinessId, Guid ItemId, string Text)
{
    private const int IdSize = 16;
    private const int Size = 3 * IdSize;

    /// <summary>Makes the key of a picture.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="picture">The picture.</param>
    /// <returns>Its key.</returns>
    public static PictureKey Create(Guid businessId, Guid itemId, ReadOnlySpan<byte> picture)
    {
        Span<byte> bytes = stackalloc byte[Size];
        businessId.TryWriteBytes(bytes);
        itemId.TryWriteBytes(bytes[IdSize..]);
        SHA256.HashData(picture).AsSpan(0, IdSize).CopyTo(bytes[(2 * IdSize)..]);
        return new PictureKey(businessId, itemId, Base64Url.EncodeToString(bytes));
    }

    /// <summary>Reads what stood in an address.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The key, or null if it is none.</returns>
    public static PictureKey? TryRead(string text)
    {
        if (text.Length != Base64Url.GetEncodedLength(Size) || !Base64Url.IsValid(text)) return null;
        var bytes = Base64Url.DecodeFromChars(text);
        return bytes.Length == Size ? new PictureKey(new Guid(bytes.AsSpan(0, IdSize)), new Guid(bytes.AsSpan(IdSize, IdSize)), text) : null;
    }
}
