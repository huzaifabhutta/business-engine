namespace Engine.Runtime.Documents;

/// <summary>The payload of a "clock.behind" event.</summary>
/// <param name="LastSaleAt">When the last sale was made, by the same clock.</param>
/// <param name="ClockSays">What the clock says now.</param>
public sealed record ClockDifference(DateTimeOffset LastSaleAt, DateTimeOffset ClockSays);
