using Engine.Contracts.Security;
using Engine.Runtime.Security;

namespace App.Cloud.Online;

/// <summary>Someone of our support. They are in the settings of the server, so that a page can never add one.</summary>
/// <param name="Name">What owners see.</param>
/// <param name="KeyHash">The hash of their own key.</param>
public sealed record SupportMember(string Name, string KeyHash)
{
    /// <summary>Reads the list from one text.</summary>
    /// <param name="text">Such as "Ayesha=HASH;Bilal=HASH".</param>
    /// <returns>The members.</returns>
    /// <exception cref="FormatException">An entry has another form.</exception>
    public static IReadOnlyList<SupportMember> Read(string? text) =>
    [
        .. (text ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(entry =>
            entry.Split('=', StringSplitOptions.TrimEntries) is [{ Length: > 0 } name, { Length: 64 } hash]
                ? new SupportMember(name, hash) : throw new FormatException("ENGINE_SUPPORT must look like Name=HASH;Name=HASH.")),
    ];

    /// <summary>Finds who has a key.</summary>
    /// <param name="members">All members.</param>
    /// <param name="key">What was typed.</param>
    /// <returns>Null when it is nobody's.</returns>
    internal static SupportMember? Find(IReadOnlyList<SupportMember> members, SecretText key) => members.FirstOrDefault(m => LongSecret.Matches(key, m.KeyHash));
}
