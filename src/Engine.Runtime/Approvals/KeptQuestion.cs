using Engine.Contracts.Approvals;
using Engine.Contracts.Sales;
using Engine.Runtime.Orders;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Approvals;

/// <summary>A question to the owners, with what is needed to see whether it still means the same.</summary>
/// <param name="Content">The question.</param>
/// <param name="AskerId">Who asked.</param>
/// <param name="Lines">What was ordered at that moment, or null if there is no order.</param>
public sealed record KeptQuestion(OwnerQuestion Content, Guid AskerId, IReadOnlyList<SaleLine>? Lines)
{
    /// <summary>Whether it still waits, by the clock too.</summary>
    /// <param name="now">The time.</param>
    /// <returns>False if somebody answered, or if it is too late.</returns>
    public bool IsWaiting(DateTimeOffset now) => Content.State == OwnerQuestionState.Waiting && now < Content.EndsAt;

    /// <summary>Whether an order is still the one that somebody asked about.</summary>
    /// <param name="order">The order as it is now, or null if there is none.</param>
    /// <returns>False if it was changed, invoiced, paid or cancelled.</returns>
    public bool IsAbout(Order? order) => Lines is null ? order is null : order is { IsOpen: true, Invoice: null } && order.HasLines(Lines);

    /// <summary>Whether an answer can still count: in time, for the same order, and before it was paid.</summary>
    /// <param name="now">The time.</param>
    /// <param name="transaction">Reads the order.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>False if it is over.</returns>
    public async Task<bool> IsOpenAsync(DateTimeOffset now, IEngineTransaction transaction, CancellationToken cancel) =>
        IsWaiting(now)
        && IsAbout(await transaction.Orders.FindAsync(Content.SubjectId, cancel).ConfigureAwait(false))
        && (Lines is not null || await transaction.Documents.FindAsync(Content.SubjectId, cancel).ConfigureAwait(false) is null);
}
