namespace App.DemoKit;

/// <summary>When a demonstration plays.</summary>
/// <param name="Clock">The clock that it moves.</param>
/// <param name="Today">The business day on which it is shown.</param>
/// <param name="Offset">How far the time of the business is from that of the world.</param>
public sealed record DemoTime(DemoClock Clock, DateOnly Today, TimeSpan Offset);
