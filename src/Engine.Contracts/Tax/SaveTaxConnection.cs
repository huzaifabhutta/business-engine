using Engine.Contracts.Commands;

namespace Engine.Contracts.Tax;

/// <summary>
/// Enters the numbers and codes for the tax authority at this site. Each site has its own, also when all other settings are managed online.
/// Real sales go on with what was entered before, until an owner sends it. Returns the version of the connection.
/// </summary>
/// <param name="Registrations">The number of each station, by station code. A station that is left out waits with its invoices.</param>
/// <param name="Classifications">The authority's code for each tax category.</param>
public sealed record SaveTaxConnection(IReadOnlyDictionary<string, string> Registrations, IReadOnlyDictionary<string, string> Classifications) : ICommand<int>;
