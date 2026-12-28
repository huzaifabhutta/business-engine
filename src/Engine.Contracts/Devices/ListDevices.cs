using Engine.Contracts.Queries;

namespace Engine.Contracts.Devices;

/// <summary>All devices of the site, also those that wait for approval.</summary>
public sealed record ListDevices : IQuery<IReadOnlyList<DeviceInfo>>;
