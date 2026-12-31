namespace Engine.Contracts.Cash;

/// <summary>A business day that is not closed yet.</summary>
/// <param name="BusinessDate">The day.</param>
/// <param name="Holders">Everyone who had cash on it.</param>
/// <param name="OpenOrders">Orders that nobody has paid yet. They stay open for the next day.</param>
public sealed record OpenDay(DateOnly BusinessDate, IReadOnlyList<CashHolder> Holders, int OpenOrders)
{
    /// <summary>Whether it can be closed. Not before it has started, which happens if the day before was closed early.</summary>
    public bool CanClose { get; init; } = true;

    /// <summary>Whether nobody closed it in time, so that new entries belong to a later day already.</summary>
    public bool IsEarlier { get; init; }

    /// <summary>What was moved without a sale, the newest first.</summary>
    public IReadOnlyList<CashMove> Moves { get; init; } = [];

    /// <summary>Who holds cash away from the drawers, from every day that is not closed.</summary>
    public IReadOnlyList<HeldAmount> Held { get; init; } = [];

    /// <summary>Every invoice that nobody has paid, the oldest first.</summary>
    public IReadOnlyList<DueInvoice> DueInvoices { get; init; } = [];
}
