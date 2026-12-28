namespace Engine.Runtime.Online;

/// <summary>Lets one person create their account once.</summary>
/// <param name="UserId">Who is invited.</param>
/// <param name="CodeHash">The hash of the code in the link.</param>
/// <param name="SealedSecret">The encrypted secret for their second step.</param>
/// <param name="EndsAt">When the link stops working.</param>
public sealed record OnlineInvitation(Guid UserId, string CodeHash, string SealedSecret, DateTimeOffset EndsAt);
