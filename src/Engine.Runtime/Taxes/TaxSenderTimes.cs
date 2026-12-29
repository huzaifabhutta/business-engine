namespace Engine.Runtime.Taxes;

/// <summary>How long the sender waits.</summary>
public sealed record TaxSenderTimes
{
    /// <summary>For the answer to an invoice. After that nobody knows whether the authority has it.</summary>
    public TimeSpan Answer { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>For the authority's service to say that it works.</summary>
    public TimeSpan Ready { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>Until something that could not be sent is tried again.</summary>
    public TimeSpan Pause { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>For the answer when the program is about to stop.</summary>
    public TimeSpan Stop { get; init; } = TimeSpan.FromSeconds(3);
}
