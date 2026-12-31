using App.Desk.Parts;
using App.Site.Printing;
using Engine.Contracts.Devices;

namespace App.Desk.Control;

/// <summary>What one printer is for: the work of some places, and the receipts of some devices. Each of them has one printer at most.</summary>
internal sealed class PrinterUses
{
    private readonly Desk _desk;
    private readonly string? _printer;
    private readonly PrinterList _all;
    private readonly IReadOnlyList<DeviceInfo> _devices;
    private readonly string[] _places;
    private readonly HashSet<string> _destinations;
    private readonly Dictionary<Guid, bool> _stations;

    /// <summary>Begins with what is linked now.</summary>
    /// <param name="desk">The app.</param>
    /// <param name="printer">The name of the printer, or null for a new one.</param>
    /// <param name="all">What is printed where.</param>
    /// <param name="devices">The devices of the site.</param>
    /// <param name="places">Where the business has work printed.</param>
    public PrinterUses(Desk desk, string? printer, PrinterList all, IReadOnlyList<DeviceInfo> devices, IReadOnlyList<string> places)
    {
        (_desk, _printer, _all) = (desk, printer, all);
        _places = [.. places.Concat(all.Destinations.Select(d => d.Destination)).Distinct(StringComparer.Ordinal)];
        _destinations = [.. all.Destinations.Where(d => d.Printer == printer).Select(d => d.Destination)];
        _stations = all.Stations.Where(s => s.Printer == printer).ToDictionary(s => s.DeviceId, s => s.HasDrawer);

        // A phone that only takes orders gives out no receipts, so it would only make the list longer.
        var own = desk.Client.Identity.DeviceId;
        _devices = [.. devices.Where(d => d is { State: DeviceState.Approved, Use: DeviceUse.Staff } && (d.StationCode is not null || d.DeviceId == own || all.Stations.Any(s => s.DeviceId == d.DeviceId)))
            .OrderBy(d => d.StationCode is null).ThenBy(d => d.StationCode, StringComparer.CurrentCultureIgnoreCase)];
        Part = new ListPart(desk.Words["printers.uses"], SwitchAsync) { OpensWith = DeskKey.Space };

        // The first printer of a site is nearly always the one for the receipts at the counter.
        if (printer is null && all.Printers.Count == 0 && _devices.Where(d => d.StationCode is not null).ToArray() is [var only]) _stations[only.DeviceId] = false;
        Draw();
    }

    /// <summary>The list to switch each of them on and off.</summary>
    public ListPart Part { get; }

    /// <summary>The places whose work comes out here.</summary>
    public IReadOnlySet<string> Destinations => _destinations;

    /// <summary>The devices whose receipts come out here, and whether their cash drawer is connected to this printer.</summary>
    public IReadOnlyDictionary<Guid, bool> Stations => _stations;

    private Task SwitchAsync(Row row)
    {
        switch (row.Subject)
        {
            case string place when !_destinations.Remove(place): _destinations.Add(place); break;
            case Guid device when !_stations.Remove(device): _stations[device] = false; break;
            case Drawer drawer: _stations[drawer.DeviceId] = !_stations.GetValueOrDefault(drawer.DeviceId); break;
        }

        Draw();
        return Task.CompletedTask;
    }

    private void Draw() => Part.Fill(
    [
        .. _devices.SelectMany(Describe),
        .. _places.Select(place => new Row(place)
        {
            Group = _desk.Words["printers.work"],
            Detail = NowAt(_all.Destinations.FirstOrDefault(d => d.Destination == place)?.Printer),
            Switch = _destinations.Contains(place),
            Subject = place,
        }),
    ]);

    private IEnumerable<Row> Describe(DeviceInfo device)
    {
        var isOn = _stations.TryGetValue(device.DeviceId, out var hasDrawer);
        yield return new Row(device.Name)
        {
            Group = _desk.Words["printers.receipts"],
            Detail = NowAt(_all.Stations.FirstOrDefault(s => s.DeviceId == device.DeviceId)?.Printer),
            Switch = isOn,
            Subject = device.DeviceId,
        };
        if (!isOn) yield break;
        yield return new Row(_desk.Words["printers.drawer-of", ("name", device.Name)]) { Group = _desk.Words["printers.receipts"], Switch = hasDrawer, Subject = new Drawer(device.DeviceId) };
    }

    /// <summary>Switching it on here takes it away from the other printer, so people have to know.</summary>
    private string? NowAt(string? printer) => printer is null || printer == _printer ? null : _desk.Words["printers.now-at", ("name", printer)];

    /// <summary>The cash drawer of a device.</summary>
    /// <param name="DeviceId">The device.</param>
    private sealed record Drawer(Guid DeviceId);
}
