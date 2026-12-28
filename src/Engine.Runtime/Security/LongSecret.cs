using System.Security.Cryptography;
using System.Text;
using Engine.Contracts.Security;

namespace Engine.Runtime.Security;

/// <summary>Device keys and sign-in codes. They are long and random, so a fast hash is enough: nobody can try them all.</summary>
internal static class LongSecret
{
    public const int MinimumLength = 32;

    public static SecretText Create(ISecretSource secrets) => new(Convert.ToHexString(secrets.Create(32)));

    public static string Hash(SecretText secret) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret.Reveal())));

    public static bool Matches(SecretText secret, string hash) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Hash(secret)), Encoding.ASCII.GetBytes(hash));
}
