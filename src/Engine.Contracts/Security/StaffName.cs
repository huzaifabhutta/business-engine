namespace Engine.Contracts.Security;

/// <summary>The name of someone who works at a site, or did before.</summary>
/// <param name="UserId">Their ID, as in the bills they made.</param>
/// <param name="Name">Their name, for former staff the one of the last day.</param>
public sealed record StaffName(Guid UserId, string Name);
