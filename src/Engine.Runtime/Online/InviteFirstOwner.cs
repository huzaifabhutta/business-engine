using Engine.Contracts.Commands;

namespace Engine.Runtime.Online;

/// <summary>Whoever runs the cloud invites an owner, because nobody of the business can sign in yet.</summary>
/// <param name="UserId">Who is invited.</param>
public sealed record InviteFirstOwner(Guid UserId) : ICommand<InvitationCode>;
