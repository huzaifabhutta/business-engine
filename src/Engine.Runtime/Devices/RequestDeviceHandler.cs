using Engine.Contracts.Commands;
using Engine.Contracts.Devices;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Security;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Devices;

/// <summary>Carries out <see cref="RequestDevice"/>.</summary>
public sealed class RequestDeviceHandler : OpenCommandHandler<RequestDevice, DeviceState>
{
    /// <inheritdoc/>
    protected override async Task<DeviceState> HandleAsync(
        RequestDevice command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var device = Device.Create(context.DeviceId, command.Name, command.Key);

        // Nobody can take over a known device by asking again with another key.
        if (await transaction.Devices.FindAsync(context.DeviceId, cancel).ConfigureAwait(false) is { } known)
        {
            if (!LongSecret.Matches(command.Key, known.KeyHash)) throw new RefusedException("device.exists", "This device is already known.");
            await transaction.Audit.AddAsync(context, "device.asked-again", context.DeviceId, new { known.State }, cancel).ConfigureAwait(false);
            return known.State;
        }

        await transaction.Devices.SaveAsync(device, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(context, "device.requested", context.DeviceId, new { command.Name }, cancel).ConfigureAwait(false);
        return device.State;
    }
}
