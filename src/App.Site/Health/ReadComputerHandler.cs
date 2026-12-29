using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;
using Engine.Storage.Backups;

namespace App.Site.Health;

/// <summary>Answers <see cref="ReadComputer"/>.</summary>
/// <param name="backups">Where the backups are.</param>
internal sealed class ReadComputerHandler(BackupFolder backups) : QueryHandler<ReadComputer, ComputerInfo>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageDevices;

    /// <inheritdoc/>
    protected override Task<ComputerInfo> HandleAsync(ReadComputer query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        Task.FromResult(new ComputerInfo(ProgramVersion.Current, backups.List() is [var newest, ..] ? newest.MadeAt : null));
}
