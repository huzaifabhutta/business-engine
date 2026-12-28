using Engine.Contracts.Commands;

namespace Engine.Contracts.Security;

/// <summary>Adds someone to the staff of a site, or changes their name or role. Everyone else stays as they are.</summary>
/// <param name="UserId">Their ID. A new one adds a person.</param>
/// <param name="Name">What the others see when they sign in.</param>
/// <param name="Role">What they may do.</param>
public sealed record SaveStaffMember(Guid UserId, string Name, StaffRole Role) : ICommand<int>;
