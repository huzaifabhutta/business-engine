namespace Engine.Runtime.Settings;

/// <summary>Someone who works at the site.</summary>
/// <param name="UserId">Their ID.</param>
/// <param name="Name">The name shown on receipts.</param>
public sealed record StaffMember(Guid UserId, string Name);
