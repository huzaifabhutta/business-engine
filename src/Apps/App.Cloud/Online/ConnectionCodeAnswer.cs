namespace App.Cloud.Online;

/// <summary>The code that an owner types on the computer of the branch.</summary>
/// <param name="Code">Such as "K7QF-MXP2-RTAB-22YH".</param>
/// <param name="EndsAt">Until when it works.</param>
internal sealed record ConnectionCodeAnswer(string Code, DateTimeOffset EndsAt);
