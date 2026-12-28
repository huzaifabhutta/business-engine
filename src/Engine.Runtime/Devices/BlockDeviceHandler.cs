using Engine.Contracts.Devices;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Devices;

/// <summary>Carries out <see cref="BlockDevice"/>.</summary>
public sealed class BlockDeviceHandler : CommandHandler<BlockDevice, DeviceState>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageDevices;

    /// <inheritdoc/>
    protected override async Task<DeviceState> HandleAsync(
        BlockDevice command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(command.Reason)) throw new RefusedException("device.reason-missing", "Please give a reason.");

        // Otherwise the last device could block itself, and nobody could get in any more.
        if (command.DeviceId == moment.Context.DeviceId) throw new RefusedException("device.own", "A device cannot block itself.");
        var device = await transaction.Devices.FindAsync(command.DeviceId, cancel).ConfigureAwait(false)
            ?? throw new RefusedException("device.unknown", "This device did not ask to be used.");

        await transaction.Devices.SaveAsync(device with { State = DeviceState.Blocked }, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("device.blocked", moment, new { command.DeviceId, device.Name, command.Reason }, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(
            moment.Context, "device.blocked", command.DeviceId, new { device.Name, command.Reason }, cancel).ConfigureAwait(false);
        return DeviceState.Blocked;
    }
}
