namespace Engine.Runtime.Settings;

/// <summary>A device that sells. It has its own invoice numbers and its own cash drawer.</summary>
/// <param name="DeviceId">The device.</param>
/// <param name="Code">Its part of the invoice number, for example "1".</param>
public sealed record Station(Guid DeviceId, string Code);
