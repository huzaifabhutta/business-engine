using Engine.Contracts.Security;

namespace Engine.Runtime.Online;

/// <summary>What the owner reads out to support.</summary>
/// <param name="Code">Such as "K7QF-MXP2-RTAB". It is given once, and a repeated command shows only stars.</param>
/// <param name="EndsAt">Until when it works.</param>
public sealed record SupportCode(SecretText Code, DateTimeOffset EndsAt);
