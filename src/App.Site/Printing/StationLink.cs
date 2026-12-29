namespace App.Site.Printing;

/// <summary>Where the receipts of one device are printed.</summary>
/// <param name="DeviceId">The device that asks for the receipt.</param>
/// <param name="Printer">The name of the printer.</param>
/// <param name="HasDrawer">Whether the cash drawer of this device is connected to that printer.</param>
public sealed record StationLink(Guid DeviceId, string Printer, bool HasDrawer);
