using Engine.Contracts.Commands;
using Engine.Contracts.Devices;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Devices;
using Engine.Runtime.Security;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Recovery;

/// <summary>Carries out <see cref="RenewAccess"/>.</summary>
/// <param name="hasher">Makes the hash of the PIN.</param>
public sealed class RenewAccessHandler(PinHasher hasher) : OpenCommandHandler<RenewAccess, RenewedAccess>
{
    /// <inheritdoc/>
    protected override async Task<RenewedAccess> HandleAsync(RenewAccess command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var settings = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false)
            ?? throw new RefusedException("settings.missing", "These records belong to no site.");
        var stations = (await transaction.Devices.ReadAsync(cancel).ConfigureAwait(false)).Where(d => d is { StationCode: not null, State: DeviceState.Approved });
        var device = stations.OrderBy(d => d.StationCode, StringComparer.Ordinal).FirstOrDefault(d => command.StationCode is null || d.StationCode == command.StationCode)
            ?? throw new RefusedException("device.unknown", "There is no such counter.");
        var owner = settings.Staff.First(s => s.Role == StaffRole.Owner);

        // The same device, so that its drawer and its invoice numbers go on.
        await transaction.Devices.SaveAsync(device with { KeyHash = Device.Create(device.DeviceId, device.Name, command.DeviceKey).KeyHash }, cancel).ConfigureAwait(false);
        if (command.OwnerPin is { } pin)
        {
            await transaction.Staff.SavePinAsync(owner.UserId, hasher.Hash(pin), cancel).ConfigureAwait(false);
            await transaction.Staff.EndSessionsAsync(owner.UserId, null, cancel).ConfigureAwait(false);
        }

        await transaction.Audit.AddAsync(context, "site.access-renewed", device.DeviceId, new { device.StationCode, owner.UserId, owner.Name }, cancel).ConfigureAwait(false);
        return new RenewedAccess(device.DeviceId, device.StationCode!, owner.Name);
    }
}
