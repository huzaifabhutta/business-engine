using Engine.Contracts.Commands;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;
using Engine.Storage;

namespace App.Site;

/// <summary>
/// The cloud has many businesses in one database, but the computer of a site has only one. A second one would take its place on every
/// screen, although its records are still there.
/// </summary>
/// <param name="inner">Sets up the site.</param>
/// <param name="database">The database of this computer.</param>
/// <param name="folder">Holds the key of a computer that was connected before, or null if there is no such folder.</param>
internal sealed class OnlySiteHandler(SetUpSiteHandler inner, SqliteDatabase database, DataFolder? folder) : OpenCommandHandler<SetUpSite, int>
{
    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(SetUpSite command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        // The transaction already holds the only place to write, so nobody can come in between.
        if (await database.FindSiteAsync(cancel).ConfigureAwait(false) is not null) throw new RefusedException("settings.exist", "This computer already belongs to a site.");
        if (command.Settings.Mode != OperatingMode.Test) throw new RefusedException("settings.mode-fixed", "A new site begins with testing. An owner goes live later.");
        var version = (int)await inner.HandleAsync(command, context, transaction, cancel).ConfigureAwait(false);

        // Before the site is there. Otherwise a computer that stops right now would have a site that the cloud does not know.
        folder?.UsePreparedKey(context.SiteId);
        return version;
    }
}
