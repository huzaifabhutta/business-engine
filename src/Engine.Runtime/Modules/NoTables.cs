using Engine.Contracts.Modules;

namespace Engine.Runtime.Modules;

/// <summary>What the engine's own reports get, because only modules have tables of their own.</summary>
internal sealed class NoTables : IModuleTables
{
    public Task<int> ExecuteAsync(string sql, CancellationToken cancel, params (string Name, object? Value)[] values) => throw Fault();

    public Task<IReadOnlyList<T>> QueryAsync<T>(
        string sql, Func<IModuleRow, T> read, CancellationToken cancel, params (string Name, object? Value)[] values) => throw Fault();

    private static InvalidOperationException Fault() => new("Only reports of modules have tables of their own.");
}
