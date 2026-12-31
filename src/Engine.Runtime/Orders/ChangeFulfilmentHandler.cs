using Engine.Contracts.Orders;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Closing;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Reports;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Orders;

/// <summary>Carries out <see cref="ChangeFulfilment"/>.</summary>
public sealed class ChangeFulfilmentHandler : CommandHandler<ChangeFulfilment, FulfilmentStatus>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override async Task<FulfilmentStatus> HandleAsync(
        ChangeFulfilment command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var before = await OrderRecorder.FindAsync(command.OrderId, transaction, cancel).ConfigureAwait(false);
        FulfilmentSteps.Check(before.Status, command.Status, command.Reason);

        if (command.Status == FulfilmentStatus.Completed && before.SaleId is null)
            throw new RefusedException("order.unpaid", "This order is not paid yet.");

        if (command.Status == FulfilmentStatus.Cancelled)
        {
            OrderRecorder.CheckNotInvoiced(before);
            var started = await moment.Modules.FindStartedAsync(command.OrderId, moment, transaction, cancel).ConfigureAwait(false);
            if (before.Content.Lines.Any(l => started.GetValueOrDefault(l.LineId) > 0) || before.Status is not (FulfilmentStatus.Requested or FulfilmentStatus.Accepted))
                moment.Require(EnginePermissions.CancelStarted);

            // After a failed delivery the goods are back, and the return of the sale is a command of its own.
            if (before.SaleId is not null && before.Status != FulfilmentStatus.Failed)
                throw new RefusedException("order.already-sold", "This order is paid. Refund it instead.");
            var value = Money.Sum(before.Content.Lines.Select(l => Money.Round((l.Quantity * l.UnitPrice) - l.Discount)));
            await ExceptionRecorder.AddAsync(
                ExceptionKind.Cancellation, value, command.OrderId, command.Reason, moment, transaction, cancel).ConfigureAwait(false);
            if (before.SaleId is null)
            {
                await OrderRecorder.PostAdvancesAsync(
                    command.OrderId, before.Content.Advances, CashMovementKind.PaidOut, moment, transaction, cancel).ConfigureAwait(false);
            }
        }

        var order = before with { Status = command.Status, CashHolderId = command.CashHolderId ?? before.CashHolderId, Version = before.Version + 1 };
        await OrderRecorder.SaveAsync(order, "order.moved", moment, transaction, cancel).ConfigureAwait(false);
        await OrderRecorder.AuditAsync(
            moment.Context, order.Status == FulfilmentStatus.Cancelled ? "order.cancelled" : "order.moved", order, new { from = before.Status, to = order.Status, command.Reason }, transaction, cancel).ConfigureAwait(false);
        return order.Status;
    }
}
