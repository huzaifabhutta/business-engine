using System.Security.Cryptography;
using Engine.Contracts.Security;

namespace App.Site.Secrets;

/// <summary>Encrypts what this computer has to keep secret, so that a copied file is worth nothing elsewhere. Only the Windows app has one.</summary>
public interface ISecretProtection
{
    /// <summary>Encrypts a secret.</summary>
    /// <param name="secret">The secret.</param>
    /// <returns>One line of text that may be stored.</returns>
    string Protect(SecretText secret);

    /// <summary>Decrypts it again, on the same computer.</summary>
    /// <param name="stored">What <see cref="Protect"/> returned.</param>
    /// <returns>The secret.</returns>
    /// <exception cref="CryptographicException">It comes from another computer, or it was changed.</exception>
    SecretText Unprotect(string stored);
}
