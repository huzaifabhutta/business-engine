using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Engine.Contracts.Security;
using Engine.Core.Refusals;

namespace Engine.Runtime.Security;

/// <summary>
/// Turns PINs into hashes that take long to try out. A PIN has few digits, so a stolen database could still be tried through
/// in time. The lock after 5 wrong PINs and the approval of devices are what protects it in daily use.
/// </summary>
/// <param name="secrets">Gives the random part of each hash.</param>
/// <param name="rounds">More rounds are slower for everyone.</param>
public sealed class PinHasher(ISecretSource secrets, int rounds = PinHasher.StandardRounds)
{
    /// <summary>The advice of OWASP for PBKDF2 with SHA-256.</summary>
    public const int StandardRounds = 600_000;

    private const int HashLength = 32;

    /// <summary>Makes the text that is stored.</summary>
    /// <param name="pin">4 to 8 digits.</param>
    /// <returns>The method, rounds, random part and hash.</returns>
    public string Hash(SecretText pin)
    {
        if (pin.Reveal() is not { Length: >= 4 and <= 8 } digits || !digits.All(char.IsAsciiDigit))
            throw new RefusedException("pin.invalid", "A PIN must have 4 to 8 digits.");
        var salt = secrets.Create(16);
        return string.Create(
            CultureInfo.InvariantCulture, $"pbkdf2-sha256${rounds}${Convert.ToHexString(salt)}${Convert.ToHexString(Derive(digits, salt, rounds))}");
    }

    /// <summary>Checks a PIN.</summary>
    /// <param name="pin">What was typed.</param>
    /// <param name="stored">The text that was stored.</param>
    /// <returns>True when it is the same PIN.</returns>
    public static bool Matches(SecretText pin, string stored)
    {
        var parts = stored.Split('$');
        var hash = Derive(pin.Reveal(), Convert.FromHexString(parts[2]), int.Parse(parts[1], CultureInfo.InvariantCulture));
        return CryptographicOperations.FixedTimeEquals(hash, Convert.FromHexString(parts[3]));
    }

    private static byte[] Derive(string pin, byte[] salt, int rounds) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(pin), salt, rounds, HashAlgorithmName.SHA256, HashLength);
}
