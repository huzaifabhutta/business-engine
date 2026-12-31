namespace Engine.Contracts.Activity;

/// <summary>One thing that somebody did.</summary>
/// <param name="At">When.</param>
/// <param name="UserId">Who did it. Empty for the program itself.</param>
/// <param name="Person">Their name, also when they no longer work here. Null for the program itself.</param>
/// <param name="Action">An engine name such as "sale.returned". The app looks up its words.</param>
/// <param name="Subject">What it was done to: the name of an item, a person or a customer, or the number of an invoice.</param>
/// <param name="Facts">What changed, or what was entered.</param>
public sealed record ActivityInfo(DateTimeOffset At, Guid UserId, string? Person, string Action, string? Subject, IReadOnlyList<ActivityFact> Facts)
{
    /// <summary>What modules know about the order that it was done to, such as where the customer sits.</summary>
    public IReadOnlyDictionary<string, string>? OrderAttributes { get; init; }
}
