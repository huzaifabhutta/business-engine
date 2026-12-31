using Engine.Contracts.Security;

namespace Engine.Runtime.Online;

/// <summary>What an owner types on the computer of the branch.</summary>
/// <param name="Code">Such as "K7QF-MXP2-RTAB-22YH". It is given once, and a repeated command shows only stars.</param>
/// <param name="EndsAt">Until when it works.</param>
public sealed record ConnectionCode(SecretText Code, DateTimeOffset EndsAt);
