namespace App.Site.Updates;

/// <summary>How often the program looks for updates, and whether one can be installed.</summary>
internal sealed record UpdateTimes
{
    public TimeSpan Pause { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>Between two questions to the cloud.</summary>
    public TimeSpan Ask { get; init; } = TimeSpan.FromHours(4);

    /// <summary>After a broken connection.</summary>
    public TimeSpan Again { get; init; } = TimeSpan.FromMinutes(5);

    public TimeSpan AfterProblem { get; init; } = TimeSpan.FromHours(1);
}
