using Engine.Contracts.Devices;
using Engine.Runtime.Devices;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlDeviceStore(SqlScope scope) : IDeviceStore
{
    public Task SaveAsync(Device device, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO devices (business_id, site_id, device_id, name, station_code, state, key_hash, used_for)
        VALUES (@business, @site, @id, @name, @station, @state, @key, @use)
        ON CONFLICT (business_id, site_id, device_id) DO UPDATE SET name = excluded.name, station_code = excluded.station_code,
          state = excluded.state, key_hash = excluded.key_hash, used_for = excluded.used_for
        """,
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("id", device.DeviceId), ("name", device.Name),
        ("station", device.StationCode), ("state", device.State.ToString()), ("key", device.KeyHash), ("use", device.Use.ToString()));

    public async Task<Device?> FindAsync(Guid deviceId, CancellationToken cancel) =>
        (await ReadWhereAsync("device_id = @id", cancel, ("id", deviceId)).ConfigureAwait(false)).SingleOrDefault();

    public async Task<IReadOnlyList<Device>> ReadAsync(CancellationToken cancel) => await ReadWhereAsync("1 = 1", cancel).ConfigureAwait(false);

    private Task<List<Device>> ReadWhereAsync(string condition, CancellationToken cancel, params (string, object?)[] values) => scope.Session.QueryAsync(
        $"SELECT device_id, name, station_code, state, key_hash, used_for FROM devices WHERE business_id = @business AND site_id = @site AND {condition} ORDER BY name, device_id",
        r => new Device(r.GetGuid(0), r.GetString(1), r.GetStringOrNull(2), r.GetEnum<DeviceState>(3), r.GetString(4)) { Use = r.GetEnum<DeviceUse>(5) },
        cancel, [("business", scope.BusinessId), ("site", scope.SiteId), .. values]);
}
