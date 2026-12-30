namespace Engine.Contracts.Cash;

/// <summary>A closed business day.</summary>
/// <param name="BusinessDate">The day.</param>
/// <param name="Holders">The result for everyone who had cash.</param>
public sealed record DayClosing(DateOnly BusinessDate, IReadOnlyList<HolderClosing> Holders)
{
    /// <summary>The invoices that nobody had paid when the day was closed. Their money is not in any count.</summary>
    public IReadOnlyList<DueInvoice> DueInvoices { get; init; } = [];
}
