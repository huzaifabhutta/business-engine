using Engine.Contracts.Queries;

namespace Engine.Contracts.Cash;

/// <summary>The closing of a day. Operators get only the cash of their own station and what they carried themselves.</summary>
/// <param name="BusinessDate">The closed day.</param>
public sealed record ReadClosing(DateOnly BusinessDate) : IQuery<DayClosing>;
