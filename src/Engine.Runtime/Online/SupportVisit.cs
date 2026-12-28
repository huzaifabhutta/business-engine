namespace Engine.Runtime.Online;

/// <summary>Someone of support opened the business.</summary>
/// <param name="Visitor">Who.</param>
/// <param name="Reason">Why, in their own words.</param>
/// <param name="StartedAt">When.</param>
public sealed record SupportVisit(string Visitor, string Reason, DateTimeOffset StartedAt);
