namespace Engine.Runtime.Online;

/// <summary>Someone who may sign in over the internet.</summary>
/// <param name="UserId">The same person as in the staff list.</param>
/// <param name="SiteId">The site whose audit log records their signing in.</param>
/// <param name="SignInName">What they type. No two people in any business have the same.</param>
/// <param name="PasswordHash">The password as a slow hash.</param>
/// <param name="SealedSecret">The encrypted secret of the second step.</param>
/// <param name="LastStep">The last code that was used, because each works once.</param>
public sealed record OnlineAccount(Guid UserId, Guid SiteId, string SignInName, string PasswordHash, string SealedSecret, long LastStep);
