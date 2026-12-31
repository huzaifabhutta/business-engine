using Engine.Contracts.Queries;

namespace Engine.Contracts.Pages;

/// <summary>How the person who asks arranged a page.</summary>
/// <param name="Page">For example "dashboard".</param>
public sealed record ReadPageLayout(string Page) : IQuery<PageLayout>;
