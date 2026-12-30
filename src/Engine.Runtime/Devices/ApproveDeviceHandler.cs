using Engine.Contracts.Devices;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Devices;

/// <summary>Carries out <see cref="ApproveDevice"/>.</summary>
public sealed class ApproveDeviceHandler : CommandHandler<ApproveDevice, DeviceState>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageDevices;

    /// <inheritdoc/>
    protected override async Task<DeviceState> HandleAsync(
        ApproveDevice command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var devices = await transaction.Devices.ReadAsync(cancel).ConfigureAwait(false);
        var device = devices.FirstOrDefault(d => d.DeviceId == command.DeviceId)
            ?? throw new RefusedException("device.unknown", "This device did not ask to be used.");
        if (command.StationCode is { } code)
        {
            SiteSettings.CheckCode(code);
            if (devices.Any(d => d.StationCode == code && d.DeviceId != command.DeviceId))
                throw new RefusedException("device.station-used", $"Station {code} belongs to another device.");
        }

        if (command is { Use: DeviceUse.Display, StationCode: not null })
            throw new RefusedException("device.display-station", "A display takes no payments, so it has no station code.");

        // The invoice numbers of a station belong together, so its code stays with it.
        if (device.StationCode is not null && command.StationCode != device.StationCode)
            throw new RefusedException("device.station-fixed", $"This device is station {device.StationCode} and must stay it.");

        await transaction.Devices.SaveAsync(
            device with { State = DeviceState.Approved, StationCode = command.StationCode, Use = command.Use }, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync(
            "device.approved", moment, new { command.DeviceId, device.Name, command.StationCode, command.Use }, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(
            moment.Context, "device.approved", command.DeviceId, new { device.Name, command.StationCode, command.Use }, cancel).ConfigureAwait(false);
        return DeviceState.Approved;
    }
}
