using Engine.Contracts.Cash;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Closing;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Cash;

/// <summary>Carries out <see cref="CloseDay"/>.</summary>
public sealed class CloseDayHandler : CommandHandler<CloseDay, DayClosing>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<DayClosing> HandleAsync(
        CloseDay command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        await CheckDateAsync(command.BusinessDate, moment, transaction, cancel).ConfigureAwait(false);

        var entries = await transaction.Cash.ReadAsync(command.BusinessDate, cancel).ConfigureAwait(false);
        var movements = entries.Select(StaffCash.ToMovement).ToArray();
        var staff = await StaffCash.ReadAsync(moment, transaction, cancel).ConfigureAwait(false);
        CashCount[] nothing =
        [
            .. staff.Where(p => p.Days.Any(d => d.Date == command.BusinessDate && d.Amount == Money.Zero) && command.Counts.All(c => c.HolderId != p.UserId))
                .Select(p => new CashCount(p.UserId, 0)),
        ];
        CheckCounts([.. command.Counts, .. nothing], movements);

        var closing = new DayClosing(command.BusinessDate, [.. command.Counts.Concat(nothing).Select(count =>
        {
            var result = CashClosing.Close(count.HolderId, movements, new Money(count.Counted));
            return new HolderClosing(count.HolderId, result.Expected.Amount, result.Counted.Amount, result.Difference.Amount);
        })])
        {
            DueInvoices = await DueInvoices.ReadAsync(moment, transaction, cancel).ConfigureAwait(false),
        };

        await transaction.Closings.AddAsync(closing, moment.Stamp, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("day.closed", moment, closing, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "day.closed", null, closing, cancel).ConfigureAwait(false);

        // Whoever gave everything to a drawer counted nothing, so nobody has to read about them. The records have them, or the day would look unfinished.
        return closing with { Holders = [.. closing.Holders.Where(h => nothing.All(n => n.HolderId != h.HolderId))] };
    }

    private static async Task CheckDateAsync(DateOnly date, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (await transaction.Closings.FindLastDateAsync(cancel).ConfigureAwait(false) is { } last && date <= last)
            throw new RefusedException("closing.day-closed", "This day is already closed.");

        // After an early closing, new entries belong to tomorrow. If that day were closed too, the sales of tomorrow would have the wrong date.
        if (date > moment.StartedDate) throw new RefusedException("closing.day-not-started", "This day has not started yet.");
        if (await transaction.Closings.FindFirstOpenDateAsync(cancel).ConfigureAwait(false) is { } first && first < date)
            throw new RefusedException("closing.earlier-day-open", FormattableString.Invariant($"Close {first:yyyy-MM-dd} first."));
    }

    private static void CheckCounts(IReadOnlyList<CashCount> counts, CashMovement[] movements)
    {
        if (counts.DistinctBy(c => c.HolderId).Count() != counts.Count)
            throw new RefusedException("closing.count-repeated", "The same cash was counted twice.");

        // The message does not say how much is expected, so nobody can count towards it.
        var missing = movements.Select(m => m.HolderId).Except(counts.Select(c => c.HolderId)).Count();
        if (missing > 0) throw new RefusedException("closing.count-missing", $"{missing} more must count their cash first.");
    }
}
