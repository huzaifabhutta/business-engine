using Engine.Contracts.Commands;
using Engine.Runtime.Settings;

namespace Engine.Runtime.Online;

/// <summary>Someone registers a new business online. The sender becomes its first owner. Its computer is connected later.</summary>
/// <param name="Settings">What the first site begins with. The sender is its only member of staff.</param>
public sealed record RegisterBusiness(SiteSettings Settings) : ICommand<InvitationCode>;
