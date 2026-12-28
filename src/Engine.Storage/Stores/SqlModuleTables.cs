using Engine.Contracts.Modules;
using Engine.Storage.Schema;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

/// <summary>The own tables of one module.</summary>
/// <param name="scope">The transaction of the engine.</param>
/// <param name="module">The name of the module.</param>
internal sealed class SqlModuleTables(SqlScope scope, string module) : IModuleTables
{
    public Task<int> ExecuteAsync(string sql, CancellationToken cancel, params (string Name, object? Value)[] values) =>
        scope.Session.ExecuteAsync(sql, cancel, Prepare(sql, values));

    public async Task<IReadOnlyList<T>> QueryAsync<T>(
        string sql, Func<IModuleRow, T> read, CancellationToken cancel, params (string Name, object? Value)[] values) =>
        await scope.Session.QueryAsync(sql, r => read(new SqlModuleRow(r)), cancel, Prepare(sql, values)).ConfigureAwait(false);

    private (string, object?)[] Prepare(string sql, (string Name, object? Value)[] values)
    {
        ModuleTableRules.CheckUse(module, sql);
        if (values.Any(v => v.Name is "business" or "site")) throw new InvalidOperationException("The engine itself fills in the business and the site.");
        return
        [
            ("business", scope.BusinessId), .. sql.Contains("@site", StringComparison.Ordinal) ? [("site", scope.SiteId)] : Array.Empty<(string, object?)>(),
            .. values.Select(v => (v.Name, Convert(v.Value))),
        ];
    }

    private static object? Convert(object? value) => value switch
    {
        null or string or long or Guid => value,
        int number => (long)number,
        bool flag => flag ? 1L : 0L,
        DateOnly date => SqlText.From(date),
        DateTimeOffset time => SqlText.From(time),
        Enum choice => choice.ToString(),
        _ => throw new InvalidOperationException($"{value.GetType().Name} cannot be stored exactly. Store money as whole paisa and quantity as whole thousandths."),
    };
}
