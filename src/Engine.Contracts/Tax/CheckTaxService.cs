using Engine.Contracts.Queries;

namespace Engine.Contracts.Tax;

/// <summary>
/// Asks whether the program of the tax authority answers on the computer of the site. Nothing is sent to the authority.
/// The answer is false if there is no such program, if it was not started, or if it needs too long.
/// </summary>
public sealed record CheckTaxService : IQuery<bool>;
