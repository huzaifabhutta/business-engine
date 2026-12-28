using Engine.Contracts.Security;

namespace Engine.Runtime.Online;

/// <summary>An invitation for the person who gives it on.</summary>
/// <param name="UserId">Who is invited.</param>
/// <param name="Code">The secret part of the link. It is given once, and a repeated command shows only stars.</param>
/// <param name="EndsAt">When it stops working.</param>
public sealed record InvitationCode(Guid UserId, SecretText Code, DateTimeOffset EndsAt);
