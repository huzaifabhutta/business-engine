using Engine.Contracts.Security;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace App.Site.Licences;

/// <summary>Carries out <see cref="RenewLicence"/>.</summary>
/// <param name="wish">Takes the wish. The internet may be slow, and nobody at the site should wait for it.</param>
internal sealed class RenewLicenceHandler(Wish wish) : CommandHandler<RenewLicence, bool>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageDevices;

    /// <inheritdoc/>
    public override bool HasEvent => false;

    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(RenewLicence command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        await transaction.Audit.AddAsync(moment.Context, "licence.asked", moment.Context.SiteId, command, cancel).ConfigureAwait(false);
        wish.Add();
        return true;
    }
}
