using Engine.Contracts.Security;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Carries out <see cref="InviteOwner"/>.</summary>
public sealed class InviteOwnerHandler(InvitationMaker maker) : CommandHandler<InviteOwner, InvitationCode>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    public override bool HasEvent => false;

    /// <inheritdoc/>
    protected override Task<InvitationCode> HandleAsync(
        InviteOwner command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        maker.InviteAsync(command.UserId, moment.Settings, moment.Context, transaction, cancel);
}
