using Engine.Contracts.Commands;

namespace Engine.Contracts.Tax;

/// <summary>
/// Ends the time of testing. From now on every invoice is real and goes to the tax authority. There is no way back.
/// Returns the version of the connection.
/// </summary>
/// <param name="Registrations">The numbers for real sales, by station code. Numbers that were used for testing are refused.</param>
public sealed record GoLive(IReadOnlyDictionary<string, string> Registrations) : ICommand<int>;
