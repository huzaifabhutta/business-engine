using Engine.Runtime.Sales;

namespace Engine.Runtime.Storage;

/// <summary>Discounts above the limit that someone allowed before the payment.</summary>
public interface IDiscountStore
{
    /// <summary>Adds an approval.</summary>
    /// <param name="approval">What was allowed, and by whom.</param>
    /// <param name="at">The time.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is added.</returns>
    Task AddAsync(DiscountApproval approval, DateTimeOffset at, CancellationToken cancel);

    /// <summary>Finds the latest approval that is enough for an amount.</summary>
    /// <param name="subjectId">The order, or the sale if there is no order.</param>
    /// <param name="amount">What the customer need not pay.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The approval, or null if nobody allowed that much.</returns>
    Task<DiscountApproval?> FindAsync(Guid subjectId, decimal amount, CancellationToken cancel);
}
