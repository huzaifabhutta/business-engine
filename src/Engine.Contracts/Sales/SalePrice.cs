namespace Engine.Contracts.Sales;

/// <summary>The totals of a sale before it is paid. They differ where the tax depends on the way of paying.</summary>
/// <param name="Cash">If anything is paid in cash, by transfer, by cheque or on credit.</param>
/// <param name="Digital">If everything is paid by card, Raast or wallet.</param>
public sealed record SalePrice(SaleTotal Cash, SaleTotal Digital)
{
    /// <summary>The discount that someone else has to approve before this person can complete the sale. Null if there is no need.</summary>
    public decimal? ApprovalNeeded { get; init; }
}
