namespace App.Site.Updates;

/// <summary>How often the program looks whether an update can be installed.</summary>
internal sealed record UpdateTimes
{
    public TimeSpan Pause { get; init; } = TimeSpan.FromMinutes(1);

    public TimeSpan AfterProblem { get; init; } = TimeSpan.FromHours(1);
}
