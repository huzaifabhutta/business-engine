using Engine.Runtime.Devices;

namespace Engine.Runtime.Storage;

/// <summary>The devices of a site.</summary>
public interface IDeviceStore
{
    /// <summary>Adds a device, or replaces the one with the same ID.</summary>
    /// <param name="device">The device.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task SaveAsync(Device device, CancellationToken cancel);

    /// <summary>Finds a device.</summary>
    /// <param name="deviceId">Its ID.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The device, or null.</returns>
    Task<Device?> FindAsync(Guid deviceId, CancellationToken cancel);

    /// <summary>Reads all devices of the site, also waiting and blocked ones.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The devices by name.</returns>
    Task<IReadOnlyList<Device>> ReadAsync(CancellationToken cancel);
}
