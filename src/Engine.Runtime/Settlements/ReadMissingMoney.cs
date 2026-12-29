using Engine.Contracts.Queries;

namespace Engine.Runtime.Settlements;

/// <summary>Asks for the payments whose money should have come by now. The evening page asks for it by itself, so that the figures of the day never wait for it.</summary>
/// <param name="Date">The last of the 30 days that count. Money is missing only days after a sale, so one day alone would never show any.</param>
public sealed record ReadMissingMoney(DateOnly Date) : IQuery<IReadOnlyList<MissingAtSite>>;
