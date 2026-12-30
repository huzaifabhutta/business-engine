using Engine.Contracts.Security;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace App.Site.Backups;

/// <summary>Carries out <see cref="MakeBackup"/>.</summary>
/// <param name="wish">Wakes whoever makes the backups.</param>
internal sealed class MakeBackupHandler(BackupWish wish) : CommandHandler<MakeBackup, bool>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageDevices;

    /// <inheritdoc/>
    public override bool HasEvent => false;

    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(MakeBackup command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        await transaction.Audit.AddAsync(moment.Context, "backup.asked", moment.Context.SiteId, command, cancel).ConfigureAwait(false);
        wish.Add();
        return true;
    }
}
