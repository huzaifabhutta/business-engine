using System.Security.Cryptography;
using System.Text;
using App.Site.Secrets;
using Engine.Contracts.Security;

namespace App.Windows.Secrets;

/// <summary>
/// Encrypts with the protection that is part of Windows. The key belongs to the computer and not to a person, because the program
/// can run as a service, and because a new Windows password must not cost the shop its keys.
/// </summary>
public sealed class WindowsProtection : ISecretProtection
{
    /// <summary>Another program that asks Windows by accident does not get our secrets.</summary>
    private static readonly byte[] Purpose = Encoding.UTF8.GetBytes("BusinessEngine.Secrets.1");

    /// <inheritdoc/>
    public string Protect(SecretText secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(secret.Reveal()), Purpose, DataProtectionScope.LocalMachine));
    }

    /// <inheritdoc/>
    public SecretText Unprotect(string stored) =>
        new(Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(stored), Purpose, DataProtectionScope.LocalMachine)));
}
