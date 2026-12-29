namespace App.Updates.Programs;

/// <summary>How long the launcher waits.</summary>
public sealed record SupervisorTimes
{
    /// <summary>Before the first new start after a crash. Doubled each time.</summary>
    public TimeSpan FirstPause { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>The longest pause between two starts.</summary>
    public TimeSpan LongestPause { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>After running this long, a crash counts as the first one again.</summary>
    public TimeSpan Healthy { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>For the first start of a new version.</summary>
    public TimeSpan Trial { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>For ending cleanly. Windows itself waits a little longer when the computer is switched off.</summary>
    public TimeSpan Stop { get; init; } = TimeSpan.FromSeconds(20);
}
