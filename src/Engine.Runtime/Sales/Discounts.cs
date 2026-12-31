using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Runtime.Items;
using Engine.Runtime.Reports;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Sales;

/// <summary>What customers did not have to pay. Operators can only give small discounts, and an owner sees all of them.</summary>
/// <param name="Full">The price of everything without any discount.</param>
/// <param name="Discount">Discounts on lines and on the bill.</param>
/// <param name="LowerPrice">What was charged below the prices of the items.</param>
internal sealed record Discounts(Money Full, Money Discount, Money LowerPrice)
{
    public static Discounts Of(IReadOnlyList<SaleLine> lines, Dictionary<Guid, Item> items, Bill bill)
    {
        var full = Money.Sum(lines.Select(l => Money.Round(l.Quantity * FullPrice(l, items[l.ItemId]))));
        var asked = Money.Sum(lines.Select(l => Money.Round(l.Quantity * l.UnitPrice)));
        return new Discounts(full, bill.Discount, full - asked);
    }

    /// <summary>Whether it is more than this person may give alone. Whoever does not work at a counter may give nothing alone.</summary>
    public bool IsTooMuchFor(SiteMoment moment) =>
        (Discount + LowerPrice).Amount * 100 > Full.Amount * (moment.Allows(EnginePermissions.Sell) ? moment.Settings.OperatorDiscountPercent : 0) && !moment.Allows(EnginePermissions.LargeDiscount);

    /// <summary>Finds who allowed it, if this person may not give it alone.</summary>
    /// <returns>The approval. Null if there is no need for one, or if there is none.</returns>
    public async Task<DiscountApproval?> FindApprovalAsync(Guid subjectId, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        IsTooMuchFor(moment) ? await transaction.Discounts.FindAsync(subjectId, (Discount + LowerPrice).Amount, cancel).ConfigureAwait(false) : null;

    /// <summary>Refuses a discount that is too much for this person, unless someone allowed it.</summary>
    /// <returns>Who allowed it, if that was needed.</returns>
    public async Task<DiscountApproval?> CheckLimitAsync(Guid subjectId, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var approval = await FindApprovalAsync(subjectId, moment, transaction, cancel).ConfigureAwait(false);
        if (approval is null && IsTooMuchFor(moment)) moment.Require(EnginePermissions.LargeDiscount);
        return approval;
    }

    public async Task RecordAsync(Guid saleId, DiscountApproval? approval, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (Discount > Money.Zero)
        {
            await ExceptionRecorder.AddAsync(ExceptionKind.Discount, Discount, saleId, null, moment, transaction, cancel, approval).ConfigureAwait(false);
            await transaction.Audit.AddAsync(
                moment.Context, "discount.given", saleId, new { amount = Discount, approval?.Reason, approvedBy = approval?.ApproverName }, cancel).ConfigureAwait(false);
        }

        if (LowerPrice > Money.Zero)
        {
            await ExceptionRecorder.AddAsync(ExceptionKind.LowerPrice, LowerPrice, saleId, null, moment, transaction, cancel, approval).ConfigureAwait(false);
            await transaction.Audit.AddAsync(
                moment.Context, "price.lowered", saleId, new { amount = LowerPrice, approval?.Reason, approvedBy = approval?.ApproverName }, cancel).ConfigureAwait(false);
        }
    }

    /// <summary>The price of a variant is not known here, so its module must check it.</summary>
    private static decimal FullPrice(SaleLine line, Item item) =>
        line.VariantId is null ? Math.Max(line.UnitPrice, item.Price.Amount) : line.UnitPrice;
}
