namespace Engine.Contracts.Devices;

/// <summary>A device as managers see it.</summary>
/// <param name="DeviceId">Its ID.</param>
/// <param name="Name">So that people recognise it.</param>
/// <param name="StationCode">Its part of the invoice number, or null if it takes no payments.</param>
/// <param name="State">Whether it may be used.</param>
/// <param name="Use">What it is for.</param>
public sealed record DeviceInfo(Guid DeviceId, string Name, string? StationCode, DeviceState State, DeviceUse Use);
