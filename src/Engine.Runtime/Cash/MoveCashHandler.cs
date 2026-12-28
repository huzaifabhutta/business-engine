using Engine.Contracts.Cash;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Closing;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Cash;

/// <summary>Carries out <see cref="MoveCash"/>.</summary>
public sealed class MoveCashHandler : CommandHandler<MoveCash, DateOnly>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<DateOnly> HandleAsync(
        MoveCash command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (command.Amount <= 0) throw new RefusedException("cash.amount-invalid", "The amount must be more than zero.");
        if (command.Kind != CashMoveKind.OpeningFloat && string.IsNullOrWhiteSpace(command.Reason))
            throw new RefusedException("cash.reason-missing", "Please give a reason.");

        var kind = command.Kind switch
        {
            CashMoveKind.OpeningFloat => CashMovementKind.OpeningFloat,
            CashMoveKind.PaidIn => CashMovementKind.PaidIn,
            CashMoveKind.PaidOut => CashMovementKind.PaidOut,
            _ => throw new RefusedException("cash.kind-unknown", "This kind of cash movement does not exist."),
        };

        var entry = new CashEntry(command.HolderId, kind, new Money(command.Amount), command.Reason, null, null, moment.Stamp);
        await transaction.Cash.AddAsync(entry, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("cash.moved", moment, entry, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(
            moment.Context, "cash.moved", command.HolderId, new { entry.Kind, entry.Amount, entry.Reason }, cancel).ConfigureAwait(false);
        return moment.BusinessDate;
    }
}
