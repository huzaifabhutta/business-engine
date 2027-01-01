namespace App.Desk.Connection;

/// <summary>How long the app waits for the site.</summary>
internal sealed record ClientTimes
{
    /// <summary>For one answer.</summary>
    public TimeSpan Answer { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>For opening or restoring a backup, which can hold the sales of years.</summary>
    public TimeSpan Backup { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>Before the next try. Longer each time.</summary>
    public TimeSpan Pause { get; init; } = TimeSpan.FromMilliseconds(400);

    /// <summary>Without a sign of life while listening.</summary>
    public TimeSpan Silence { get; init; } = TimeSpan.FromSeconds(40);

    /// <summary>Before listening again.</summary>
    public TimeSpan Again { get; init; } = TimeSpan.FromSeconds(1.5);

    /// <summary>Between two looks at the start, for example whether this computer was approved.</summary>
    public TimeSpan Look { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>Between two looks at what the site needs, such as paper.</summary>
    public TimeSpan Care { get; init; } = TimeSpan.FromSeconds(5);
}
