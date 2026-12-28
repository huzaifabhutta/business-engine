namespace Engine.Runtime.Online;

/// <summary>Who sends a request over the internet.</summary>
/// <param name="UserId">The owner, or the owner who let a visitor in.</param>
/// <param name="BrowserId">The browser, or the visit.</param>
/// <param name="IsVisitor">True for support, who can only look.</param>
public sealed record OnlinePerson(Guid UserId, Guid BrowserId, bool IsVisitor);
