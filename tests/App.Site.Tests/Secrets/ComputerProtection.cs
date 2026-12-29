using System.Security.Cryptography;
using App.Site.Secrets;
using Engine.Contracts.Security;
using Engine.Runtime.Online;
using Engine.Storage;

namespace App.Site.Tests.Secrets;

/// <summary>Stands in for the protection of Windows. Each computer has a key of its own.</summary>
internal sealed class ComputerProtection : ISecretProtection
{
    private readonly SecretBox _box = new(new SecretText(RandomNumberGenerator.GetHexString(64)), new SystemSecretSource());

    /// <summary>The folders that others on this computer cannot open.</summary>
    public List<string> Closed { get; } = [];

    public string Protect(SecretText secret) => _box.Seal(secret, Guid.Empty);

    public SecretText Unprotect(string stored) => _box.Open(stored, Guid.Empty);

    public void CloseFolder(string folder)
    {
        Assert.True(Directory.Exists(folder));
        Closed.Add(folder);
    }
}
