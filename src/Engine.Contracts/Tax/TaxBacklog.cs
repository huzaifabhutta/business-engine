namespace Engine.Contracts.Tax;

/// <summary>What still has to happen at the tax authority.</summary>
/// <param name="IsConnected">Whether this site sends its invoices at all.</param>
/// <param name="WaitingCount">How many wait to be sent by themselves.</param>
/// <param name="Invoices">First all that a person has to decide about, then the oldest ones that wait. At most 200 of each.</param>
public sealed record TaxBacklog(bool IsConnected, int WaitingCount, IReadOnlyList<TaxBacklogInvoice> Invoices);
