namespace App.Site.Printing;

/// <summary>How long printing waits.</summary>
internal sealed record PrintTimes
{
    /// <summary>Until a printer that needs help is tried again.</summary>
    public TimeSpan Retry { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>How long a customer can be expected to wait. Later, nobody wants the receipt any more, and it can be printed again as a copy.</summary>
    public TimeSpan Receipt { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>A drawer that opens later than this would open when nobody stands there.</summary>
    public TimeSpan Drawer { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>For the print that is under way when the program stops.</summary>
    public TimeSpan Stop { get; init; } = TimeSpan.FromSeconds(5);
}
