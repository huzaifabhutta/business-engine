using Engine.Contracts.Devices;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Devices;

/// <summary>Answers <see cref="ListDevices"/>.</summary>
public sealed class ListDevicesHandler : QueryHandler<ListDevices, IReadOnlyList<DeviceInfo>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageDevices;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<DeviceInfo>> HandleAsync(
        ListDevices query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var devices = await transaction.Devices.ReadAsync(cancel).ConfigureAwait(false);
        return [.. devices.Select(d => new DeviceInfo(d.DeviceId, d.Name, d.StationCode, d.State, d.Use))];
    }
}
