namespace Engine.Contracts.Cash;

/// <summary>A closed business day.</summary>
/// <param name="BusinessDate">The day.</param>
/// <param name="Holders">The result for everyone who had cash.</param>
public sealed record DayClosing(DateOnly BusinessDate, IReadOnlyList<HolderClosing> Holders);
