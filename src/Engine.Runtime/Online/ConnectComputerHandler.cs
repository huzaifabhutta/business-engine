using Engine.Contracts.Commands;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Security;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Carries out <see cref="ConnectComputer"/>.</summary>
public sealed class ConnectComputerHandler(TimeProvider time) : OpenCommandHandler<ConnectComputer, ConnectedSite>
{
    /// <inheritdoc/>
    protected override async Task<ConnectedSite> HandleAsync(
        ConnectComputer command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (command.Key.Reveal().Length < LongSecret.MinimumLength) throw new RefusedException("request.invalid", "The key of the computer is too short.");
        var (kept, key) = (await transaction.Online.FindConnectionCodeAsync(cancel).ConfigureAwait(false), LongSecret.Hash(command.Key));
        if (kept is null || kept.CodeHash != CreateConnectionCodeHandler.Hash(command.Code) || kept.EndsAt <= time.GetUtcNow()) throw Unknown();

        // The same computer may ask again, because its answer can get lost.
        if (kept.UsedKeyHash is { } used && used != key) throw Unknown();
        var settings = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false)
            ?? throw new RefusedException("settings.missing", "This site is not set up yet.");

        // The code stays good for the right program.
        if (settings.Modules.Except(command.Modules).Any()) throw new RefusedException("connection.other-program", "This business needs another program.");
        if (kept.UsedKeyHash is null)
        {
            if (await transaction.Online.HasRecordsAsync(cancel).ConfigureAwait(false)) throw CreateConnectionCodeHandler.InUse();
            await transaction.Online.SaveConnectionCodeAsync(kept with { UsedKeyHash = key }, cancel).ConfigureAwait(false);
            await transaction.Online.ConnectSiteAsync(key, cancel).ConfigureAwait(false);
        }

        await transaction.Audit.AddAsync(
            context with { UserId = kept.UserId }, "connection.made", null, new { IsRepeated = kept.UsedKeyHash is not null }, cancel).ConfigureAwait(false);
        return new ConnectedSite(context.BusinessId, context.SiteId, kept.UserId, settings);
    }

    /// <summary>The same for a wrong code, an old one and one that was used.</summary>
    /// <returns>The refusal.</returns>
    internal static RefusedException Unknown() => new("connection.code-wrong", "This code is not right, was already used, or is older than 7 days.");
}
