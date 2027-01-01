namespace Engine.Runtime.Online;

/// <summary>The newest code for the computer of a site, as it is stored.</summary>
/// <param name="UserId">The owner who asked for it.</param>
/// <param name="CodeHash">The hash of the code.</param>
/// <param name="EndsAt">Until when it works.</param>
/// <param name="UsedKeyHash">The hash of the key of the computer that used it, or null.</param>
/// <param name="IsReplacement">Whether that computer takes the place of another one.</param>
public sealed record KeptConnectionCode(Guid UserId, string CodeHash, DateTimeOffset EndsAt, string? UsedKeyHash, bool IsReplacement);
