using Engine.Contracts.Commands;

namespace Engine.Contracts.Tax;

/// <summary>
/// Ends the time of testing. The site begins again with all its settings and without any sale, and from then on every sale is real, and its
/// invoice goes to the tax authority. There is no way back. Everybody signs in again.
/// </summary>
/// <param name="Registrations">The numbers for real sales, by station code. Numbers that were used for testing are refused.</param>
/// <param name="IsConnected">
/// False for a business that does not send its invoices to an authority. Its receipts say so, and it can connect later. No numbers are needed then.
/// </param>
public sealed record GoLive(IReadOnlyDictionary<string, string> Registrations, bool IsConnected = true) : ICommand<bool>;
