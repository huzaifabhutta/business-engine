using Engine.Contracts.Modules;

namespace Engine.Runtime.Modules;

/// <summary>Lets a module use its tables only during its turn.</summary>
/// <param name="tables">The tables.</param>
/// <param name="turn">The turn.</param>
internal sealed class TemporaryTables(IModuleTables tables, ModuleTurn turn) : IModuleTables
{
    public Task<int> ExecuteAsync(string sql, CancellationToken cancel, params (string Name, object? Value)[] values) =>
        turn.UseAsync(() => tables.ExecuteAsync(sql, cancel, values), cancel);

    public Task<IReadOnlyList<T>> QueryAsync<T>(
        string sql, Func<IModuleRow, T> read, CancellationToken cancel, params (string Name, object? Value)[] values) =>
        turn.UseAsync(() => tables.QueryAsync(sql, read, cancel, values), cancel);
}
