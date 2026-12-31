using Engine.Contracts.Pages;

namespace Engine.Runtime.Storage;

/// <summary>How people arranged their pages.</summary>
public interface IPageStore
{
    /// <summary>Finds how a person arranged a page. Null if it is the original page.</summary>
    Task<IReadOnlyList<PageBlock>?> FindAsync(Guid userId, string page, CancellationToken cancel);

    /// <summary>Keeps it instead of what was there. Null is the original page.</summary>
    Task SaveAsync(Guid userId, string page, IReadOnlyList<PageBlock>? blocks, CancellationToken cancel);
}
