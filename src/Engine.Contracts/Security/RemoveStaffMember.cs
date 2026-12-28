using Engine.Contracts.Commands;

namespace Engine.Contracts.Security;

/// <summary>Takes someone off the staff of a site. What they did stays in all records.</summary>
/// <param name="UserId">Who leaves.</param>
public sealed record RemoveStaffMember(Guid UserId) : ICommand<int>;
