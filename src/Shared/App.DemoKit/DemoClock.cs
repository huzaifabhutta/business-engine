namespace App.DemoKit;

/// <summary>A clock that the demonstration moves, so that eight weeks of sales take a few seconds.</summary>
/// <param name="now">Where it begins.</param>
public sealed class DemoClock(DateTimeOffset now) : TimeProvider
{
    /// <summary>The time that everything in the program sees.</summary>
    public DateTimeOffset Now { get; set; } = now;

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
}
