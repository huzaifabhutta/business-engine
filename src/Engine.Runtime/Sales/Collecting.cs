using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Sales;

/// <summary>Payments away from the counter. Such a device has no invoice numbers and no drawer, so it uses the numbers of a counter, and the person holds the cash.</summary>
internal static class Collecting
{
    /// <summary>Checks that this person can take money on this device.</summary>
    /// <param name="orderId">The order that is paid. Only a counter sells without one.</param>
    /// <param name="moment">The device and the person.</param>
    /// <param name="transaction">Knows the counters.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The moment to go on with.</returns>
    public static async Task<SiteMoment> PrepareAsync(Guid? orderId, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (moment.Device.StationCode is not null)
        {
            moment.Require(EnginePermissions.Sell);
            return moment;
        }

        // Whoever belongs to a counter hears that this device is none.
        if (moment.Allows(EnginePermissions.Sell) && !CanCollect(moment)) _ = moment.StationCode;
        moment.Require(EnginePermissions.Collect);
        moment.RequirePart(EngineParts.Collecting);
        if (orderId is null) throw new RefusedException("payment.order-missing", "Away from the counter, only orders can be paid.");
        return moment with { Counter = await FindCounterAsync(transaction, cancel).ConfigureAwait(false) ?? throw new RefusedException("device.no-station", "No counter was approved yet.") };
    }

    /// <summary>Whether this person may take payments away from the counter.</summary>
    public static bool CanCollect(SiteMoment moment) => moment.Allows(EnginePermissions.Collect) && !moment.Settings.PartsOff.Contains(EngineParts.Collecting);

    /// <summary>The first counter. Its invoice numbers and its registration at the tax authority count for all payments away from a counter.</summary>
    public static async Task<Devices.Device?> FindCounterAsync(IEngineTransaction transaction, CancellationToken cancel) =>
        (await transaction.Devices.ReadAsync(cancel).ConfigureAwait(false)).Where(d => d is { StationCode: not null, State: Contracts.Devices.DeviceState.Approved })
            .MinBy(d => d.StationCode, StringComparer.Ordinal);
}
