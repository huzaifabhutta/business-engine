namespace App.Cloud.Online;

/// <summary>The code that the owner reads out.</summary>
/// <param name="Code">Such as "K7QF-MXP2-RTAB".</param>
/// <param name="EndsAt">Until when it works.</param>
internal sealed record SupportCodeAnswer(string Code, DateTimeOffset EndsAt);
