using Engine.Contracts.Commands;

namespace Engine.Contracts.Devices;

/// <summary>Lets a device be used, or lets a blocked one be used again.</summary>
/// <param name="DeviceId">The device.</param>
/// <param name="StationCode">Its part of the invoice number, such as "1". Without it, the device cannot take payments.</param>
public sealed record ApproveDevice(Guid DeviceId, string? StationCode) : ICommand<DeviceState>;
