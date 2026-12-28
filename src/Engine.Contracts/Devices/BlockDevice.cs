using Engine.Contracts.Commands;

namespace Engine.Contracts.Devices;

/// <summary>Refuses a device from now on.</summary>
/// <param name="DeviceId">The device.</param>
/// <param name="Reason">Why, for example because it was lost.</param>
public sealed record BlockDevice(Guid DeviceId, string Reason) : ICommand<DeviceState>;
