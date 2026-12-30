using Engine.Contracts.Devices;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Security;

namespace Engine.Runtime.Devices;

/// <summary>A PC, tablet or phone that is used at the site.</summary>
/// <param name="DeviceId">Its ID.</param>
/// <param name="Name">So that people recognise it.</param>
/// <param name="StationCode">Its part of the invoice number. Without it, the device cannot take payments.</param>
/// <param name="State">Whether it may be used.</param>
/// <param name="KeyHash">Proves that it is the same device.</param>
public sealed record Device(Guid DeviceId, string Name, string? StationCode, DeviceState State, string KeyHash)
{
    /// <summary>What it is for.</summary>
    public DeviceUse Use { get; init; }

    /// <summary>Makes a device that waits for approval.</summary>
    /// <param name="deviceId">Its ID.</param>
    /// <param name="name">So that people recognise it.</param>
    /// <param name="key">The key that it made for itself.</param>
    /// <returns>The device.</returns>
    public static Device Create(Guid deviceId, string name, SecretText key)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new RefusedException("device.name-missing", "The device needs a name.");
        if (key.Reveal().Length < LongSecret.MinimumLength) throw new RefusedException("device.key-weak", "The key of the device is too short.");
        return new Device(deviceId, name, null, DeviceState.Waiting, LongSecret.Hash(key));
    }
}
