using Engine.Contracts.Queries;

namespace Modules.SelfOrdering.Acceptance;

/// <summary>Reads which orders of guests wait for the staff, besides the first one of each.</summary>
public sealed record ReadAcceptance : IQuery<Acceptance>;
