using System.Text.Json;
using Engine.Contracts.Pages;
using Engine.Runtime.Json;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

/// <summary>Keeps how people arranged their pages.</summary>
internal sealed class SqlPageStore(SqlScope scope) : IPageStore
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<PageBlock>?> FindAsync(Guid userId, string page, CancellationToken cancel) =>
        (await scope.Session.QueryAsync(
            "SELECT blocks_json FROM page_layouts WHERE business_id = @business AND user_id = @user AND page = @page",
            r => r.GetStringOrNull(0), cancel, ("business", scope.BusinessId), ("user", userId), ("page", page)).ConfigureAwait(false)).SingleOrDefault() is { } text
            ? JsonSerializer.Deserialize<IReadOnlyList<PageBlock>>(text, EngineJson.Options) : null;

    /// <inheritdoc/>
    public Task SaveAsync(Guid userId, string page, IReadOnlyList<PageBlock>? blocks, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO page_layouts (business_id, user_id, page, blocks_json) VALUES (@business, @user, @page, @blocks)
        ON CONFLICT (business_id, user_id, page) DO UPDATE SET blocks_json = excluded.blocks_json
        """,
        cancel, ("business", scope.BusinessId), ("user", userId), ("page", page),
        ("blocks", blocks is null ? null : JsonSerializer.Serialize(blocks, EngineJson.Options)));
}
