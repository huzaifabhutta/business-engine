using Engine.Contracts.Calls;

namespace Engine.Runtime.Calls;

/// <summary>A call as it was saved.</summary>
/// <param name="Call">The call.</param>
/// <param name="IsEnded">Whether somebody of the staff took care of it.</param>
public sealed record KnownCall(CustomerCall Call, bool IsEnded);
