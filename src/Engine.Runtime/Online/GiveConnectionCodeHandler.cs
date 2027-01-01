using Engine.Contracts.Commands;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Security;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Carries out <see cref="GiveConnectionCode"/>.</summary>
public sealed class GiveConnectionCodeHandler(ISecretSource secrets, TimeProvider time) : OpenCommandHandler<GiveConnectionCode, ConnectionCode>
{
    /// <inheritdoc/>
    protected override async Task<ConnectionCode> HandleAsync(
        GiveConnectionCode command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var settings = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false)
            ?? throw new RefusedException("settings.missing", "This site does not exist, or has sent nothing yet.");
        if (command.IsReplacement) await transaction.Online.CheckReplaceableAsync(cancel).ConfigureAwait(false);
        else if (await transaction.Online.HasRecordsAsync(cancel).ConfigureAwait(false)) throw ConnectionCodeMaker.InUse();
        var owner = settings.Staff.First(s => settings.IsOwner(s.UserId)).UserId;
        return await ConnectionCodeMaker.CreateAsync(secrets, owner, command.IsReplacement, time.GetUtcNow(), context, transaction, cancel).ConfigureAwait(false);
    }
}
