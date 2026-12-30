using Engine.Contracts.Queries;

namespace Modules.SelfOrdering.Acceptance;

/// <summary>Reads whether every order of a guest waits for the staff. Otherwise only the first one does.</summary>
public sealed record ReadAcceptance : IQuery<bool>;
