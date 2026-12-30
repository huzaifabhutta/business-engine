using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Sales;

/// <summary>Carries out <see cref="ApproveDiscount"/>.</summary>
public sealed class ApproveDiscountHandler : CommandHandler<ApproveDiscount, decimal>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.LargeDiscount;

    /// <inheritdoc/>
    protected override async Task<decimal> HandleAsync(ApproveDiscount command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (command.Amount <= 0) throw new RefusedException("discount.amount-invalid", "The discount must be more than zero.");
        if (string.IsNullOrWhiteSpace(command.Reason)) throw new RefusedException("discount.reason-missing", "Give a reason.");

        var approval = new DiscountApproval(command.SubjectId, command.Amount, command.Reason.Trim(), moment.Operator.UserId, moment.Operator.Name);
        await transaction.Discounts.AddAsync(approval, moment.Time, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("discount.approved", moment, approval, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "discount.approved", command.SubjectId, new { approval.Amount, approval.Reason }, cancel).ConfigureAwait(false);
        return approval.Amount;
    }
}
