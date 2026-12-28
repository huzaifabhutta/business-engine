using Engine.Contracts.Commands;

namespace Engine.Runtime.Online;

/// <summary>An owner invites another owner of the site.</summary>
/// <param name="UserId">Who is invited.</param>
public sealed record InviteOwner(Guid UserId) : ICommand<InvitationCode>;
