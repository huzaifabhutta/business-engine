using Engine.Contracts.Commands;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Security;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Carries out <see cref="AddSite"/>. The owner is not invited again, because that would sign them out.</summary>
public sealed class AddSiteHandler(ISecretSource secrets, TimeProvider time) : OpenCommandHandler<AddSite, ConnectionCode>
{
    /// <inheritdoc/>
    protected override async Task<ConnectionCode> HandleAsync(AddSite command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var settings = command.Settings;
        var owner = await RegisterBusinessHandler.AddFirstSettingsAsync(settings, transaction, cancel).ConfigureAwait(false);
        var others = await transaction.Settings.ReadAllSitesAsync(cancel).ConfigureAwait(false);
        if (!others.Any(o => o.SiteId != context.SiteId && o.Settings.IsOwner(owner)))
            throw new RefusedException("settings.owner-missing", "The owner of a new site must be an owner of the business already.");
        if (others.Any(o => o.SiteId != context.SiteId && o.Settings.SiteCode == settings.SiteCode))
            throw new RefusedException("settings.code-used", "Another site of this business uses this code already.");

        await transaction.Audit.AddAsync(context, "site.added", null, new { settings.SiteName, settings.SiteCode }, cancel).ConfigureAwait(false);
        return await ConnectionCodeMaker.CreateAsync(secrets, owner, isReplacement: false, time.GetUtcNow(), context, transaction, cancel).ConfigureAwait(false);
    }
}
