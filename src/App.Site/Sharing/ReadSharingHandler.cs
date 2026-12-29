using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace App.Site.Sharing;

/// <summary>Answers <see cref="ReadSharing"/>. The pages show the address to everyone before anybody signs in, so it is no secret.</summary>
/// <param name="sharing">Knows it.</param>
internal sealed class ReadSharingHandler(SiteSharing sharing) : QueryHandler<ReadSharing, SharingInfo>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Everyone;

    /// <inheritdoc/>
    protected override Task<SharingInfo> HandleAsync(ReadSharing query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        Task.FromResult(sharing.Info);
}
