using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Engine.Contracts.Security;
using Engine.Runtime.Security;

namespace Engine.Runtime.Online;

/// <summary>The codes of six digits that an authenticator app shows, as in RFC 6238. No message is sent, so they cost nothing and work anywhere.</summary>
public static class SecondStep
{
    private const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int Seconds = 30;

    /// <summary>Makes the secret that the app and the cloud share.</summary>
    /// <param name="secrets">Gives chance.</param>
    /// <returns>32 letters and digits that can also be typed.</returns>
    public static SecretText CreateSecret(ISecretSource secrets)
    {
        var text = new StringBuilder();
        var (bits, count) = (0, 0);
        foreach (var one in secrets.Create(20))
        {
            (bits, count) = ((bits << 8) | one, count + 8);
            for (; count >= 5; count -= 5) text.Append(Letters[(bits >> (count - 5)) & 31]);
            bits &= (1 << count) - 1;
        }

        return new SecretText(text.ToString());
    }

    /// <summary>Checks a code. Clocks may be half a minute apart.</summary>
    /// <param name="secret">The shared secret.</param>
    /// <param name="code">What was typed.</param>
    /// <param name="now">The time.</param>
    /// <param name="lastStep">The last code that was used. It and older ones do not work again.</param>
    /// <returns>The number of the code, or null when it is wrong.</returns>
    public static long? Find(SecretText secret, SecretText code, DateTimeOffset now, long lastStep)
    {
        var key = Read(secret.Reveal());
        var typed = Encoding.UTF8.GetBytes(code.Reveal().Replace(" ", string.Empty, StringComparison.Ordinal));
        var current = now.ToUnixTimeSeconds() / Seconds;
        for (var step = Math.Max(current - 1, lastStep + 1); step <= current + 1; step++)
        {
            if (CryptographicOperations.FixedTimeEquals(typed, Encoding.ASCII.GetBytes(Calculate(key, step)))) return step;
        }

        return null;
    }

    /// <summary>The code that the app shows at a time.</summary>
    /// <param name="secret">The shared secret.</param>
    /// <param name="at">The time.</param>
    /// <returns>Six digits.</returns>
    public static string Show(SecretText secret, DateTimeOffset at) => Calculate(Read(secret.Reveal()), at.ToUnixTimeSeconds() / Seconds);

    [SuppressMessage("Security", "CA5350:Do Not Use Weak Cryptographic Algorithms", Justification = "All authenticator apps know SHA-1, and many know nothing else. RFC 6238 explains why it is safe here.")]
    private static string Calculate(byte[] key, long step)
    {
        Span<byte> counter = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        var hash = HMACSHA1.HashData(key, counter);
        var number = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(hash[^1] & 15)) & 0x7fffffff;
        return (number % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    private static byte[] Read(string text)
    {
        var bytes = new List<byte>();
        var (bits, count) = (0, 0);
        foreach (var letter in text)
        {
            (bits, count) = ((bits << 5) | Letters.IndexOf(letter, StringComparison.Ordinal), count + 5);
            if (count < 8) continue;
            count -= 8;
            bytes.Add((byte)(bits >> count));
            bits &= (1 << count) - 1;
        }

        return [.. bytes];
    }
}
