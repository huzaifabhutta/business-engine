using App.Printing;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace App.Site.Printing;

/// <summary>Carries out <see cref="SavePrinters"/>.</summary>
/// <param name="printing">Uses the printers.</param>
/// <param name="hasLocalPrinters">Whether this computer can reach printers by a name.</param>
internal sealed class SavePrintersHandler(SitePrinting printing, bool hasLocalPrinters) : CommandHandler<SavePrinters, bool>
{
    /// <summary>Longer names would not fit on a button.</summary>
    private const int LongestName = 40;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageDevices;

    /// <summary>Printers belong to this computer, so nobody else has to hear of them.</summary>
    public override bool HasEvent => false;

    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(SavePrinters command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (printing.IsSandbox) throw new RefusedException("printer.sandbox", "The sandbox uses the printers of the real system. Change them there.");
        Check(command, hasLocalPrinters);
        var before = printing.Settings.Destinations.ToDictionary(d => d.Destination, d => d.Since, StringComparer.Ordinal);
        await transaction.Audit.AddAsync(moment.Context, "printers.saved", moment.Context.SiteId, command, cancel).ConfigureAwait(false);

        // The file comes last. If it cannot be written, nothing was changed.
        printing.Save(new PrinterSettings(
            command.Printers, [.. command.Destinations.Select(d => new DestinationLink(d.Destination, d.Printer, before.GetValueOrDefault(d.Destination, moment.Time)))],
            command.Stations));
        return true;
    }

    private static void Check(SavePrinters command, bool hasLocal)
    {
        foreach (var printer in command.Printers)
        {
            if (string.IsNullOrWhiteSpace(printer.Name) || printer.Name.Length > LongestName) throw new RefusedException("printer.name-invalid", "A printer needs a short name.");
            if (!PrinterConnection.IsAddress(printer.Address) || (!hasLocal && PrinterConnection.IsLocal(printer.Address))) throw new RefusedException("printer.address-invalid", $"'{printer.Address}' is no address of a printer.");

            // Sheets need a printer that understands more than the language of receipt printers.
            if (PaperSize.All.All(p => p.Name != printer.Paper || p.PageHeight is not null)) throw new RefusedException("printer.paper-unknown", "This paper size is not known.");
        }

        if (HasRepeated(command.Printers.Select(p => p.Name))) throw new RefusedException("printer.name-used", "Two printers have the same name.");

        // Two connections at the same time would mix up what is printed.
        if (HasRepeated(command.Printers.Select(p => $"{PrinterConnection.Read(p.Address)}"))) throw new RefusedException("printer.address-used", "Two printers have the same address.");

        var names = command.Printers.Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        if (!names.IsSupersetOf(command.Destinations.Select(d => d.Printer).Concat(command.Stations.Select(s => s.Printer))))
            throw new RefusedException("printer.unknown", "This printer does not exist.");
        if (HasRepeated(command.Destinations.Select(d => d.Destination)) || HasRepeated(command.Stations.Select(s => $"{s.DeviceId}")))
            throw new RefusedException("printer.link-repeated", "Something can only be printed at one printer.");
    }

    private static bool HasRepeated(IEnumerable<string> names) => names.GroupBy(n => n, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1);
}
