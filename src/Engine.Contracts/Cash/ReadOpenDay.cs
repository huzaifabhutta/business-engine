using Engine.Contracts.Queries;

namespace Engine.Contracts.Cash;

/// <summary>The first business day that is not closed yet, and who has to count their cash. Never says how much is expected.</summary>
public sealed record ReadOpenDay : IQuery<OpenDay>;
