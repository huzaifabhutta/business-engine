using System.Security.Cryptography;
using System.Text;
using Engine.Contracts.Security;

namespace Engine.Runtime.Security;

/// <summary>Device keys and sign-in codes. The same goes for the key of a site. They are long and random, so a fast hash is enough: nobody can try them all.</summary>
public static class LongSecret
{
    /// <summary>The fewest characters of a secret that someone else made.</summary>
    public const int MinimumLength = 32;

    /// <summary>Makes a new secret.</summary>
    /// <param name="secrets">Gives random bytes.</param>
    /// <returns>A text that nobody can guess.</returns>
    public static SecretText Create(ISecretSource secrets) => new(Convert.ToHexString(secrets.Create(32)));

    /// <summary>What may be saved instead of the secret.</summary>
    /// <param name="secret">The secret.</param>
    /// <returns>A text from which nobody can find the secret.</returns>
    public static string Hash(SecretText secret) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret.Reveal())));

    /// <summary>Checks a secret, and takes the same time for every wrong one.</summary>
    /// <param name="secret">What someone shows.</param>
    /// <param name="hash">What was saved.</param>
    /// <returns>Whether it is the right one.</returns>
    public static bool Matches(SecretText secret, string hash) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Hash(secret)), Encoding.ASCII.GetBytes(hash));
}
