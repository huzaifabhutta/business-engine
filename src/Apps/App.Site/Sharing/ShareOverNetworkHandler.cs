using App.Site.Practice;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace App.Site.Sharing;

/// <summary>Carries out <see cref="ShareOverNetwork"/>.</summary>
/// <param name="sharing">Opens and closes the addresses.</param>
/// <param name="test">The test database, which is shared too, or null.</param>
internal sealed class ShareOverNetworkHandler(SiteSharing sharing, TestDatabase? test = null) : CommandHandler<ShareOverNetwork, bool>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageDevices;

    /// <summary>It belongs to this computer, so nobody else has to hear of it.</summary>
    public override bool HasEvent => false;

    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(ShareOverNetwork command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (!sharing.Info.CanChange) throw new RefusedException("sharing.fixed", "The program was started with an address for everyone. Start it without one to change this here.");
        await transaction.Audit.AddAsync(moment.Context, "network.shared", moment.Context.SiteId, command, cancel).ConfigureAwait(false);

        // The file comes last. If it cannot be written, nothing was changed.
        sharing.Save(command.IsOn);
        test?.Share(command.IsOn);
        return true;
    }
}
