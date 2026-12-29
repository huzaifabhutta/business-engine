using Microsoft.Data.Sqlite;

namespace Engine.Storage.Tests;

/// <summary>Destroys the page where the finished documents begin, as a broken disk could.</summary>
internal static class DamagedFile
{
    /// <summary>Damages a database file.</summary>
    public static async Task MakeAsync(string file)
    {
        long page, size;
        await using (var connection = new SqliteConnection($"Data Source={file};Pooling=False"))
        {
            await connection.OpenAsync();
            await ReadAsync(connection, "PRAGMA wal_checkpoint(TRUNCATE)");
            page = await ReadAsync(connection, "SELECT rootpage FROM sqlite_master WHERE name = 'documents'");
            size = await ReadAsync(connection, "PRAGMA page_size");
        }

        await using var bytes = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
        bytes.Position = (page - 1) * size;
        await bytes.WriteAsync(Enumerable.Repeat((byte)0xA5, (int)size).ToArray());
    }

    private static async Task<long> ReadAsync(SqliteConnection connection, string sql)
    {
        await using var command = new SqliteCommand(sql, connection);
        return (long)(await command.ExecuteScalarAsync())!;
    }
}
