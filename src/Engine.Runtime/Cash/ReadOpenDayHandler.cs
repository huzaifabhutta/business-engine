using Engine.Contracts.Cash;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Closing;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Cash;

/// <summary>Answers <see cref="ReadOpenDay"/>.</summary>
public sealed class ReadOpenDayHandler : QueryHandler<ReadOpenDay, OpenDay>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<OpenDay> HandleAsync(ReadOpenDay query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var date = await transaction.Closings.FindFirstOpenDateAsync(cancel).ConfigureAwait(false) ?? moment.BusinessDate;
        var entries = await transaction.Cash.ReadAsync(date, cancel).ConfigureAwait(false);
        var holders = new List<CashHolder>();
        var staff = await StaffCash.ReadAsync(moment, transaction, cancel).ConfigureAwait(false);
        foreach (var holder in entries.GroupBy(e => e.HolderId))
        {
            // Whoever gave everything to a drawer has nothing to count.
            if (staff.Any(p => p.UserId == holder.Key && p.Days.Any(d => d.Date == date && d.Amount == Money.Zero))) continue;
            var name = moment.Settings.Staff.FirstOrDefault(s => s.UserId == holder.Key)?.Name
                ?? (await transaction.Devices.FindAsync(holder.Key, cancel).ConfigureAwait(false))?.Name ?? holder.Key.ToString();
            holders.Add(new CashHolder(holder.Key, name, holder.Any(e => e.Kind == CashMovementKind.OpeningFloat)));
        }

        var open = await transaction.Orders.ReadOpenAsync(cancel).ConfigureAwait(false);
        return new OpenDay(date, [.. holders.OrderBy(h => h.Name, StringComparer.Ordinal)], open.Count)
        {
            CanClose = date <= moment.StartedDate,
            IsEarlier = date < moment.BusinessDate,

            // What came in for sales is left out, because nobody may see the expected amount before the cash is counted.
            Moves =
            [
                .. entries.Where(e => e.Kind is CashMovementKind.OpeningFloat or CashMovementKind.PaidIn or CashMovementKind.PaidOut)
                    .OrderByDescending(e => e.Stamp.At)
                    .Select(e => new CashMove(e.HolderId, Enum.Parse<CashMoveKind>(e.Kind.ToString()), e.Amount.Amount, e.Reason, e.Stamp.At, e.Stamp.UserId)
                    {
                        // Whoever adds cash gives a reason, and an advance belongs to an order.
                        IsAccountPayment = e is { Kind: CashMovementKind.PaidIn, Reason: null, OrderId: null },
                    }),
            ],
            Held = await ReadHeldAsync(staff, transaction, cancel).ConfigureAwait(false),
            DueInvoices = await DueInvoices.ReadAsync(moment, transaction, cancel).ConfigureAwait(false),
        };
    }

    private static async Task<IReadOnlyList<HeldAmount>> ReadHeldAsync(IReadOnlyList<StaffCash> staff, IEngineTransaction transaction, CancellationToken cancel)
    {
        var held = new List<HeldAmount>();
        foreach (var person in staff.Where(p => p.Total != Money.Zero))
            held.Add(new HeldAmount(person.UserId, person.Name, person.Total.Amount, await transaction.Cash.FindOfferAsync(person.UserId, cancel).ConfigureAwait(false)));
        return held;
    }
}
