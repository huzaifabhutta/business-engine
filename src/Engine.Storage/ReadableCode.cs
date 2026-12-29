namespace Engine.Storage;

/// <summary>Codes that people read to each other or write down: capital letters and digits, without those that look alike.</summary>
internal static class ReadableCode
{
    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTVWXYZ";

    /// <summary>Makes one character of each byte.</summary>
    public static string From(IEnumerable<byte> bytes) => string.Concat(bytes.Select(b => Alphabet[b % Alphabet.Length]));

    /// <summary>Whether a text only has these characters.</summary>
    public static bool IsMatch(string text) => text.All(Alphabet.Contains);
}
