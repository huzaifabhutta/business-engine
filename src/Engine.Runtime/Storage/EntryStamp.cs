namespace Engine.Runtime.Storage;

/// <summary>Who added an entry, and when.</summary>
/// <param name="At">The time.</param>
/// <param name="BusinessDate">The business day it counts towards.</param>
/// <param name="UserId">The person.</param>
public sealed record EntryStamp(DateTimeOffset At, DateOnly BusinessDate, Guid UserId);
