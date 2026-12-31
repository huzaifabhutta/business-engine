using Engine.Contracts.Commands;

namespace Engine.Contracts.Security;

/// <summary>Gives permissions to one person or takes them away. It counts from their next action on.</summary>
/// <param name="UserId">The person. Owners and technicians always have the permissions of their role.</param>
/// <param name="Permissions">Everything that they may do from now on, of what <see cref="ReadPermissions"/> lists.</param>
public sealed record ChangePermissions(Guid UserId, IReadOnlyList<string> Permissions) : ICommand<int>;
