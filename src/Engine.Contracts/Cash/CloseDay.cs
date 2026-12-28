using Engine.Contracts.Commands;

namespace Engine.Contracts.Cash;

/// <summary>Closes a business day for good. The expected cash is only shown in the result, after the counting.</summary>
/// <param name="BusinessDate">The day.</param>
/// <param name="Counts">One for everyone who had cash that day.</param>
public sealed record CloseDay(DateOnly BusinessDate, IReadOnlyList<CashCount> Counts) : ICommand<DayClosing>;
