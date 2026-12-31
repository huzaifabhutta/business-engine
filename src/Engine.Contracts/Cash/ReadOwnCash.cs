using Engine.Contracts.Queries;

namespace Engine.Contracts.Cash;

/// <summary>The cash of the business that the person who asks holds.</summary>
public sealed record ReadOwnCash : IQuery<OwnCash>;
