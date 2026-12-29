using Engine.Contracts.Commands;

namespace Modules.SelfOrdering.Spots;

/// <summary>Gives a spot a new code, because the old one is misused. Whatever was printed with the old one opens nothing any more. Returns the new code.</summary>
/// <param name="SpotId">The spot.</param>
public sealed record ReplaceCode(Guid SpotId) : ICommand<string>;
