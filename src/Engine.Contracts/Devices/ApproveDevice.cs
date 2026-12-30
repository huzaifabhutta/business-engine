using Engine.Contracts.Commands;

namespace Engine.Contracts.Devices;

/// <summary>Lets a device be used, or lets a blocked one be used again.</summary>
/// <param name="DeviceId">The device.</param>
/// <param name="StationCode">Its part of the invoice number, such as "1". Without it, the device cannot take payments. A display never has one.</param>
/// <param name="Use">What the device is for.</param>
public sealed record ApproveDevice(Guid DeviceId, string? StationCode, DeviceUse Use = DeviceUse.Staff) : ICommand<DeviceState>;
