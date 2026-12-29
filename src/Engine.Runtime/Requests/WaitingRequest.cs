namespace Engine.Runtime.Requests;

/// <summary>A request as the site keeps it until the cloud says how it ended.</summary>
/// <param name="Listed">What the cloud told.</param>
/// <param name="Answer">What the staff said, or null.</param>
/// <param name="UserId">Who said it.</param>
public sealed record WaitingRequest(ListedRequest Listed, RequestAnswer? Answer, Guid? UserId);
