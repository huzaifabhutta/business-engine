using System.Security.Cryptography;
using Engine.Runtime.Security;

namespace Engine.Storage;

/// <summary>Takes random bytes from the operating system.</summary>
public sealed class SystemSecretSource : ISecretSource
{
    /// <inheritdoc/>
    public byte[] Create(int length) => RandomNumberGenerator.GetBytes(length);
}
