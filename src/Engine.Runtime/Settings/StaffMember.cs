using Engine.Contracts.Security;

namespace Engine.Runtime.Settings;

/// <summary>Someone who works at the site.</summary>
/// <param name="UserId">Their ID.</param>
/// <param name="Name">The name shown on receipts.</param>
/// <param name="Role">What they are trusted with.</param>
public sealed record StaffMember(Guid UserId, string Name, StaffRole Role)
{
    /// <summary>What an owner allowed beyond the role.</summary>
    public IReadOnlyList<string> Given { get; init; } = [];

    /// <summary>What an owner took away from the role.</summary>
    public IReadOnlyList<string> Taken { get; init; } = [];
}
