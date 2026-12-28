using Engine.Contracts.Commands;
using Engine.Contracts.Stock;
using Engine.Core.Amounts;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Stock;

/// <summary>Carries out <see cref="ChangeStock"/>.</summary>
/// <param name="time">The clock.</param>
public sealed class ChangeStockHandler(TimeProvider time) : CommandHandler<ChangeStock, decimal>
{
    /// <inheritdoc/>
    protected override async Task<decimal> HandleAsync(
        ChangeStock command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (command.Change == 0) throw new RefusedException("stock.change-invalid", "The change must not be zero.");
        if (string.IsNullOrWhiteSpace(command.Reason)) throw new RefusedException("stock.reason-missing", "Please give a reason.");
        if (await transaction.Items.FindAsync(command.ItemId, cancel).ConfigureAwait(false) is not { IsStockTracked: true })
            throw new RefusedException("stock.not-tracked", "No stock is kept of this item.");

        var moment = await SiteMoment.ReadAsync(time, context, transaction, cancel).ConfigureAwait(false);
        var entry = new StockEntry(
            command.ItemId, command.VariantId, command.StockTag, command.Location ?? StockEntry.MainLocation, new Quantity(command.Change),
            StockEntryKind.Correction, command.Reason, null, moment.Stamp);
        await transaction.Stock.AddAsync(entry, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("stock.changed", moment, entry, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(context, "stock.changed", command.ItemId, new { command.Change, command.Reason }, cancel).ConfigureAwait(false);
        return (await transaction.Stock.CountAsync(command.ItemId, cancel).ConfigureAwait(false)).Value;
    }
}
