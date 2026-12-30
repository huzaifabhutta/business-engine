namespace App.Site.Practice;

/// <summary>How long the real server waits for the sandbox.</summary>
internal sealed record SandboxTimes
{
    /// <summary>For a start. A slow computer that is busy with sales takes a while.</summary>
    public TimeSpan Start { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>For a stop, before it is ended by force.</summary>
    public TimeSpan Stop { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Between telling everyone in it that it closes, and closing it. Pages where people sign in ask every 3 seconds.</summary>
    public TimeSpan Notice { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Between two looks whether it still answers, and for each answer.</summary>
    public TimeSpan Look { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Before it is started again. It doubles each time, up to <see cref="LongestPause"/>.</summary>
    public TimeSpan FirstPause { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>The longest time before it is started again.</summary>
    public TimeSpan LongestPause { get; init; } = TimeSpan.FromMinutes(5);
}
