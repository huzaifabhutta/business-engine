using Engine.Contracts.Commands;

namespace Engine.Contracts.Pages;

/// <summary>Keeps how the person who sends it arranged a page. Nobody else's page changes.</summary>
/// <param name="Page">For example "dashboard".</param>
/// <param name="Blocks">In the order on the page, or null for the original page. At most 40.</param>
public sealed record SavePageLayout(string Page, IReadOnlyList<PageBlock>? Blocks) : ICommand<bool>;
