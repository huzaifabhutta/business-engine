using Engine.Contracts.Queries;

namespace Engine.Contracts.Activity;

/// <summary>Who did what at this site, the newest first. What is about a permission that the person does not have is left out.</summary>
/// <param name="From">The first business day.</param>
/// <param name="To">The last business day.</param>
public sealed record SearchActivity(DateOnly From, DateOnly To) : IQuery<ActivityPage>
{
    /// <summary>Only what this person did, or null for everyone.</summary>
    public Guid? UserId { get; init; }

    /// <summary>Only these actions, such as "sale.returned". Empty for all.</summary>
    public IReadOnlyList<string> Actions { get; init; } = [];

    /// <summary>What came with the page before, or null for the newest entries.</summary>
    public string? After { get; init; }
}
