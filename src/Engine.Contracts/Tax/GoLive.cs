using Engine.Contracts.Commands;

namespace Engine.Contracts.Tax;

/// <summary>
/// Ends the time of testing. The site begins again with all its settings and without any sale, and from then on every invoice is real and goes
/// to the tax authority. There is no way back. Everybody signs in again.
/// </summary>
/// <param name="Registrations">The numbers for real sales, by station code. Numbers that were used for testing are refused.</param>
public sealed record GoLive(IReadOnlyDictionary<string, string> Registrations) : ICommand<bool>;
