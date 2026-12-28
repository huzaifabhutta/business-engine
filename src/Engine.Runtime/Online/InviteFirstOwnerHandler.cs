using Engine.Contracts.Commands;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Carries out <see cref="InviteFirstOwner"/>. It never has an address in the API.</summary>
public sealed class InviteFirstOwnerHandler(InvitationMaker maker) : OpenCommandHandler<InviteFirstOwner, InvitationCode>
{
    /// <inheritdoc/>
    protected override async Task<InvitationCode> HandleAsync(
        InviteFirstOwner command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var settings = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false)
            ?? throw new RefusedException("settings.missing", "This site is not set up yet.");
        return await maker.InviteAsync(command.UserId, settings, context, transaction, cancel).ConfigureAwait(false);
    }
}
