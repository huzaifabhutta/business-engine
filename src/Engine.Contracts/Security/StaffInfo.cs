namespace Engine.Contracts.Security;

/// <summary>Someone who can sign in.</summary>
/// <param name="UserId">Their ID.</param>
/// <param name="Name">Their name.</param>
/// <param name="Role">What they may do.</param>
public sealed record StaffInfo(Guid UserId, string Name, StaffRole Role);
