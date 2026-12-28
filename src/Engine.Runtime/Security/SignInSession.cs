namespace Engine.Runtime.Security;

/// <summary>Someone who is signed in on a device.</summary>
/// <param name="CodeHash">The hash of the code that the device keeps.</param>
/// <param name="UserId">The person.</param>
/// <param name="DeviceId">The device.</param>
/// <param name="StartedAt">When they signed in.</param>
/// <param name="EndsAt">When they must sign in again.</param>
public sealed record SignInSession(string CodeHash, Guid UserId, Guid DeviceId, DateTimeOffset StartedAt, DateTimeOffset EndsAt);
