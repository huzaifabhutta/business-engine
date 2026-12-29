using Engine.Storage.Sql;
using Microsoft.Data.Sqlite;

namespace Engine.Storage;

/// <summary>Finds damage in a database file, such as after a broken disk.</summary>
internal static class DatabaseCheck
{
    private const int Corrupt = 11;
    private const int NoDatabase = 26;

    /// <summary>Whether SQLite stopped because the file is damaged.</summary>
    public static bool IsDamage(SqliteException problem) => problem.SqliteErrorCode is Corrupt or NoDatabase;

    /// <summary>Reads the whole file.</summary>
    /// <param name="connection">An open connection.</param>
    /// <param name="isThorough">Whether to compare every index with its table too, which takes several times as long.</param>
    /// <param name="cancel">Stops before the check.</param>
    /// <returns>What is damaged, or null if nothing is.</returns>
    public static async Task<string?> FindDamageAsync(SqliteConnection connection, bool isThorough, CancellationToken cancel)
    {
        try
        {
            var found = await new SqlSession(connection, null).QueryAsync(
                isThorough ? "PRAGMA integrity_check(5)" : "PRAGMA quick_check(5)", r => r.GetString(0), cancel).ConfigureAwait(false);
            return found is ["ok"] ? null : string.Join("; ", found);
        }
        catch (SqliteException problem) when (IsDamage(problem))
        {
            return problem.Message;
        }
    }
}
