using Engine.Core.Amounts;
using Engine.Core.Closing;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Cash;

/// <summary>What one person holds, for each day that is not closed. A holder that is no device is a person.</summary>
/// <param name="UserId">The person.</param>
/// <param name="Name">Their name.</param>
/// <param name="Days">The amounts, the first day first.</param>
/// <param name="Entries">All their movements on these days, the first one first.</param>
internal sealed record StaffCash(Guid UserId, string Name, IReadOnlyList<(DateOnly Date, Money Amount)> Days, IReadOnlyList<CashEntry> Entries)
{
    /// <summary>Everything together.</summary>
    public Money Total => Money.Sum(Days.Select(d => d.Amount));

    /// <summary>Finds everybody with movements on a day that is not closed.</summary>
    public static async Task<IReadOnlyList<StaffCash>> ReadAsync(SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (await transaction.Closings.FindFirstOpenDateAsync(cancel).ConfigureAwait(false) is not { } first) return [];
        var devices = (await transaction.Devices.ReadAsync(cancel).ConfigureAwait(false)).Select(d => d.DeviceId).ToHashSet();
        var entries = await transaction.Cash.ReadSinceAsync(first, cancel).ConfigureAwait(false);
        return
        [
            .. entries.Where(e => !devices.Contains(e.HolderId)).GroupBy(e => e.HolderId).Select(person => new StaffCash(
                person.Key, NameOf(person.Key, moment),
                [.. person.GroupBy(e => e.Stamp.BusinessDate).OrderBy(d => d.Key).Select(d => (d.Key, CashClosing.Expect(person.Key, d.Select(ToMovement))))], [.. person]))
                .OrderBy(p => p.Name, StringComparer.Ordinal).ThenBy(p => p.UserId),
        ];
    }

    /// <summary>For the rules that need only who, why and how much.</summary>
    public static CashMovement ToMovement(CashEntry entry) => new(entry.HolderId, entry.Kind, entry.Amount);

    private static string NameOf(Guid userId, SiteMoment moment) => moment.Settings.Staff.FirstOrDefault(s => s.UserId == userId)?.Name ?? userId.ToString();
}
