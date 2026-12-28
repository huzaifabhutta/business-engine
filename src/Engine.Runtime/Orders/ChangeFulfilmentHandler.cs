using Engine.Contracts.Commands;
using Engine.Contracts.Orders;
using Engine.Core.Closing;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Orders;

/// <summary>Carries out <see cref="ChangeFulfilment"/>.</summary>
/// <param name="time">The clock.</param>
public sealed class ChangeFulfilmentHandler(TimeProvider time) : CommandHandler<ChangeFulfilment, FulfilmentStatus>
{
    /// <inheritdoc/>
    protected override async Task<FulfilmentStatus> HandleAsync(
        ChangeFulfilment command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var moment = await SiteMoment.ReadAsync(time, context, transaction, cancel).ConfigureAwait(false);
        var before = await OrderRecorder.FindAsync(command.OrderId, transaction, cancel).ConfigureAwait(false);
        FulfilmentSteps.Check(before.Status, command.Status, command.Reason);

        if (command.Status == FulfilmentStatus.Completed && before.SaleId is null)
            throw new RefusedException("order.unpaid", "This order is not paid yet.");

        if (command.Status == FulfilmentStatus.Cancelled)
        {
            // After a failed delivery the goods are back, and the return of the sale is a command of its own.
            if (before.SaleId is not null && before.Status != FulfilmentStatus.Failed)
                throw new RefusedException("order.already-sold", "This order is paid. Please make a return instead.");
            if (before.SaleId is null)
            {
                await OrderRecorder.PostAdvancesAsync(
                    command.OrderId, before.Content.Advances, CashMovementKind.PaidOut, moment, transaction, cancel).ConfigureAwait(false);
            }
        }

        var order = before with { Status = command.Status, CashHolderId = command.CashHolderId ?? before.CashHolderId, Version = before.Version + 1 };
        await OrderRecorder.SaveAsync(order, "order.moved", moment, transaction, cancel).ConfigureAwait(false);
        await OrderRecorder.AuditAsync(
            context, "order.moved", order, new { from = before.Status, to = order.Status, command.Reason }, transaction, cancel).ConfigureAwait(false);
        return order.Status;
    }
}
