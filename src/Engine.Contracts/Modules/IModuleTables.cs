namespace Engine.Contracts.Modules;

/// <summary>
/// The module's own tables, inside the engine's transaction. SQL that names any other table is refused. So is SQL without
/// <c>@business</c>, which always holds the current business. <c>@site</c> holds the current site.
/// </summary>
public interface IModuleTables
{
    /// <summary>Adds or changes rows.</summary>
    /// <param name="sql">SQL that works on SQLite and PostgreSQL.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <param name="values">The parameters: text, whole numbers, IDs, dates and times, yes or no.</param>
    /// <returns>How many rows were touched.</returns>
    Task<int> ExecuteAsync(string sql, CancellationToken cancel, params (string Name, object? Value)[] values);

    /// <summary>Reads rows.</summary>
    /// <typeparam name="T">What each row becomes.</typeparam>
    /// <param name="sql">SQL that works on SQLite and PostgreSQL.</param>
    /// <param name="read">Turns a row into a value.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <param name="values">The parameters.</param>
    /// <returns>The values in the order of the rows.</returns>
    Task<IReadOnlyList<T>> QueryAsync<T>(
        string sql, Func<IModuleRow, T> read, CancellationToken cancel, params (string Name, object? Value)[] values);
}
