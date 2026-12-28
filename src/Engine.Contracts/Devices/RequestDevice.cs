using Engine.Contracts.Commands;
using Engine.Contracts.Security;

namespace Engine.Contracts.Devices;

/// <summary>A new device asks to be used. The device is the one that sends the command.</summary>
/// <param name="Name">So that a manager recognises it.</param>
/// <param name="Key">A long random text that the device made and keeps. It proves later that it is the same device.</param>
public sealed record RequestDevice(string Name, SecretText Key) : ICommand<DeviceState>;
