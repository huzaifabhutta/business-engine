namespace App.Site.Registration;

/// <summary>Which device has the key that was asked about.</summary>
/// <param name="DeviceId">Its ID, or null if none has it.</param>
public sealed record FoundDevice(Guid? DeviceId);
