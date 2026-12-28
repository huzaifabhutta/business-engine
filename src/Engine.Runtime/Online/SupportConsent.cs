namespace Engine.Runtime.Online;

/// <summary>An owner's permission for support to look at the business.</summary>
/// <param name="PermissionId">Its ID.</param>
/// <param name="UserId">The owner who gave it. A visitor sees what this owner may see.</param>
/// <param name="CodeHash">The hash of the code that the owner reads out.</param>
/// <param name="AllowedAt">Since when.</param>
/// <param name="EndsAt">Until when.</param>
public sealed record SupportConsent(Guid PermissionId, Guid UserId, string CodeHash, DateTimeOffset AllowedAt, DateTimeOffset EndsAt);
