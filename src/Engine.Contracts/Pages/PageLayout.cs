namespace Engine.Contracts.Pages;

/// <summary>How a person arranged a page.</summary>
/// <param name="Blocks">In the order on the page, or null if the person left the page as it is.</param>
public sealed record PageLayout(IReadOnlyList<PageBlock>? Blocks);
