using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace App.Site.Printing;

/// <summary>Carries out <see cref="PrintTestPage"/>. The page itself is printed afterwards, like everything else.</summary>
/// <param name="printing">Knows the printers.</param>
internal sealed class PrintTestPageHandler(SitePrinting printing) : CommandHandler<PrintTestPage, bool>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageDevices;

    /// <inheritdoc/>
    public override bool HasEvent => false;

    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(PrintTestPage command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (printing.Settings.Printers.All(p => p.Name != command.Printer)) throw new RefusedException("printer.unknown", "This printer does not exist.");
        await transaction.Audit.AddAsync(moment.Context, "printer.tested", moment.Context.SiteId, command, cancel).ConfigureAwait(false);
        return true;
    }
}
