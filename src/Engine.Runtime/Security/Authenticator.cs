using Engine.Contracts.Commands;
using Engine.Contracts.Devices;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Devices;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Security;

/// <summary>
/// Finds out who really sent something over the network. Whatever receives requests must ask here first,
/// because the engine itself trusts the device and person that a context names.
/// </summary>
/// <param name="database">Where devices and sign-ins are.</param>
/// <param name="time">The clock.</param>
public sealed class Authenticator(IEngineDatabase database, TimeProvider time)
{
    /// <summary>Checks that a request comes from an approved device. Enough for signing in, and for nothing else.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="deviceId">The device it claims to be.</param>
    /// <param name="key">The key of the device.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when the device was recognised.</returns>
    public Task CheckDeviceAsync(Guid businessId, Guid siteId, Guid deviceId, SecretText key, CancellationToken cancel) =>
        ReadAsync(businessId, siteId, t => CheckDeviceAsync(t, deviceId, key, cancel), cancel);

    /// <summary>Finds the person who is signed in on a device. A display works without one, so there it is the display itself.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="deviceId">The device it claims to be.</param>
    /// <param name="key">The key of the device.</param>
    /// <param name="code">The code that the device got when the person signed in, or null if it has none.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The person, or the display.</returns>
    public Task<Guid> FindUserAsync(Guid businessId, Guid siteId, Guid deviceId, SecretText key, SecretText? code, CancellationToken cancel) =>
        ReadAsync(
            businessId, siteId,
            async transaction =>
            {
                var device = await CheckDeviceAsync(transaction, deviceId, key, cancel).ConfigureAwait(false);
                if (device.Use == DeviceUse.Display) return device.DeviceId;
                var session = code is null ? null : await transaction.Staff.FindSessionAsync(LongSecret.Hash(code), cancel).ConfigureAwait(false);
                return session is not null && session.DeviceId == deviceId && session.EndsAt > time.GetUtcNow()
                    ? session.UserId
                    : throw new RefusedException("staff.signed-out", "Sign in again.");
            },
            cancel);

    private static async Task<Device> CheckDeviceAsync(IEngineTransaction transaction, Guid deviceId, SecretText key, CancellationToken cancel)
    {
        // An unknown device and a wrong key get the same answer, so nobody can find out which devices exist.
        var device = await transaction.Devices.FindAsync(deviceId, cancel).ConfigureAwait(false);
        if (device is null || !LongSecret.Matches(key, device.KeyHash))
            throw new RefusedException("device.not-recognised", "This device was not recognised.");
        return device.State switch
        {
            DeviceState.Approved => device,
            DeviceState.Blocked => throw new RefusedException("device.blocked", "This device was blocked."),
            _ => throw new RefusedException("device.not-approved", "A manager has to approve this device first."),
        };
    }

    private async Task<T> ReadAsync<T>(Guid businessId, Guid siteId, Func<IEngineTransaction, Task<T>> read, CancellationToken cancel)
    {
        try
        {
            var transaction = await database.BeginReadAsync(businessId, siteId, cancel).ConfigureAwait(false);
            await using (transaction.ConfigureAwait(false)) return await read(transaction).ConfigureAwait(false);
        }
        catch (RefusedException refusal)
        {
            throw new CommandRefusedException(refusal.Code, refusal.Message, refusal);
        }
    }
}
