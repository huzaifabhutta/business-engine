using System.Data.Common;
using System.Text;
using Engine.Storage.Schema;
using Engine.Storage.Sql;
using Microsoft.Data.Sqlite;
using Npgsql;

namespace Engine.Storage.Tests;

/// <summary>A new database for one test, which can also be reached around the engine to check its own protection.</summary>
internal sealed class RawDatabase : IAsyncDisposable
{
    // Creating all tables takes much longer than copying them.
    private static readonly Lazy<Task<byte[]>> Prepared = new(PrepareAsync);
    private readonly DirectoryInfo? _folder;
    private readonly PostgresServer? _server;

    private RawDatabase(DatabaseKind kind, string owner, string app, DirectoryInfo? folder, PostgresServer? server)
    {
        (Kind, OwnerConnection, AppConnection, _folder, _server) = (kind, owner, app, folder, server);
    }

    public DatabaseKind Kind { get; }

    /// <summary>Where the files of a SQLite database are.</summary>
    public string Folder => _folder!.FullName;

    public string OwnerConnection { get; }

    public string AppConnection { get; }

    public SqlDialect Dialect => Kind == DatabaseKind.Sqlite ? new SqliteDialect() : new PostgresDialect();

    public static async Task<RawDatabase> CreateAsync(DatabaseKind kind, PostgresServer server, bool withStructure = true)
    {
        if (kind == DatabaseKind.Postgres)
        {
            var name = await server.CreateDatabaseAsync(withStructure);
            return new RawDatabase(kind, server.ConnectionString(name, "owner"), server.ConnectionString(name, PostgresDialect.Role), null, server);
        }

        var folder = Directory.CreateTempSubdirectory("engine-db");
        var connection = $"Data Source={Path.Combine(folder.FullName, "site.db")}";
        var database = new RawDatabase(kind, connection, connection, folder, null);
        if (withStructure) await File.WriteAllBytesAsync(Path.Combine(folder.FullName, "site.db"), await Prepared.Value);
        return database;
    }

    /// <summary>A folder for a SQLite file that a test puts there itself.</summary>
    public static RawDatabase CreateEmpty()
    {
        var folder = Directory.CreateTempSubdirectory("engine-db");
        var connection = $"Data Source={Path.Combine(folder.FullName, "site.db")}";
        return new RawDatabase(DatabaseKind.Sqlite, connection, connection, folder, null);
    }

    public async Task<DbConnection> OpenAsync(bool asOwner = false)
    {
        var text = asOwner ? OwnerConnection : AppConnection;
        DbConnection connection = Kind == DatabaseKind.Sqlite ? new SqliteConnection(text) : new NpgsqlConnection(text);
        await connection.OpenAsync();
        return connection;
    }

    private static async Task<byte[]> PrepareAsync()
    {
        var folder = Directory.CreateTempSubdirectory("engine-db");
        var file = Path.Combine(folder.FullName, "site.db");
        await using (var connection = new SqliteConnection($"Data Source={file};Pooling=False"))
        {
            await connection.OpenAsync();
            await StructureUpdater.UpdateAsync(connection, new SqliteDialect(), "engine", StructureStep.Engine, CancellationToken.None);
        }

        var bytes = await File.ReadAllBytesAsync(file);
        folder.Delete(recursive: true);
        return bytes;
    }

    public async Task UpdateAsync(string component, IReadOnlyList<StructureStep> steps)
    {
        await using var connection = await OpenAsync(asOwner: true);
        await StructureUpdater.UpdateAsync(connection, Dialect, component, steps, CancellationToken.None);
    }

    /// <summary>Runs SQL as the program would, for one business.</summary>
    public Task<int> ExecuteAsync(string sql, Guid? business = null) =>
        RunAsAppAsync(session => session.ExecuteAsync(sql, CancellationToken.None), business);

    /// <summary>Reads one value as the program would, for one business.</summary>
    public async Task<T> ReadAsAppAsync<T>(string sql, Guid? business) =>
        (await RunAsAppAsync(session => session.QueryAsync(sql, r => r.GetFieldValue<T>(0), CancellationToken.None), business)).Single();

    /// <summary>Reads one value, past all separation.</summary>
    public async Task<T> ReadAsync<T>(string sql)
    {
        await using var connection = await OpenAsync(asOwner: true);
        await using var command = connection.CreateCommand();
        // The owner of the tables is separated too, so it steps aside for this one check.
        command.CommandText = Kind == DatabaseKind.Postgres ? $"SET row_security = off; {sql}" : sql;
        return (T)Convert.ChangeType((await command.ExecuteScalarAsync())!, typeof(T), System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>All that someone finds who steals the database, as one text.</summary>
    public async Task<string> ReadEverythingAsync()
    {
        if (_folder is not null)
        {
            var text = new StringBuilder();
            foreach (var file in _folder.GetFiles())
            {
                // The database is still open, so it must be shared.
                await using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream, Encoding.Latin1);
                text.Append(await reader.ReadToEndAsync());
            }

            return text.ToString();
        }

        var tables = (await ReadAsync<string>("SELECT string_agg(tablename, ',') FROM pg_tables WHERE schemaname = 'public'")).Split(',');
        return string.Concat(await Task.WhenAll(tables.Select(t => ReadAsync<string>($"SELECT COALESCE(string_agg(t::text, ' '), '') FROM {t} t"))));
    }

    private async Task<T> RunAsAppAsync<T>(Func<SqlSession, Task<T>> work, Guid? business)
    {
        await using var connection = await OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var session = new SqlSession(connection, transaction);
        if (Kind == DatabaseKind.Postgres && business is not null)
            await session.QueryAsync($"SELECT set_config('{PostgresDialect.BusinessSetting}', @id, true)", _ => 0, CancellationToken.None, ("id", business.ToString()));
        var result = await work(session);
        await transaction.CommitAsync();
        return result;
    }

    /// <summary>Runs any SQL with full rights, to prepare a large sample.</summary>
    public async Task ExecuteAsOwnerAsync(string sql)
    {
        await using var connection = await OpenAsync(asOwner: true);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = 120;
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Destroys the page where the finished documents begin, as a broken disk could.</summary>
    public Task DamageAsync() => DamageAsync(Path.Combine(Folder, "site.db"));

    /// <summary>The same for any file that nobody uses at the moment.</summary>
    public static async Task DamageAsync(string file)
    {
        long page, size;
        await using (var connection = new SqliteConnection($"Data Source={file};Pooling=False"))
        {
            await connection.OpenAsync();
            var session = new SqlSession(connection, null);
            await session.QueryAsync("PRAGMA wal_checkpoint(TRUNCATE)", _ => 0, CancellationToken.None);
            page = (await session.QueryAsync("SELECT rootpage FROM sqlite_master WHERE name = 'documents'", r => r.GetInt64(0), CancellationToken.None)).Single();
            size = (await session.QueryAsync("PRAGMA page_size", r => r.GetInt64(0), CancellationToken.None)).Single();
        }

        await using var bytes = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
        bytes.Position = (page - 1) * size;
        await bytes.WriteAsync(Enumerable.Repeat((byte)0xA5, (int)size).ToArray());
    }

    /// <summary>Changes protected rows, as someone with full access to the database could.</summary>
    public async Task TamperAsync(string table, string sql)
    {
        await using var connection = await OpenAsync(asOwner: true);
        await using var command = connection.CreateCommand();
        command.CommandText = Kind == DatabaseKind.Sqlite ? $"DROP TRIGGER IF EXISTS {table}_refuse_update; DROP TRIGGER IF EXISTS {table}_refuse_delete; {sql}" : sql;
        Assert.True(await command.ExecuteNonQueryAsync() > 0, "Nothing was changed.");
    }

    /// <summary>Tries to add a copy of an existing row to another business day, past the engine.</summary>
    public async Task CopyToAsync(string table, DateOnly businessDate, Guid business)
    {
        await using var connection = await OpenAsync(asOwner: true);
        await using var command = connection.CreateCommand();
        var read = Kind == DatabaseKind.Sqlite ? $"SELECT name FROM pragma_table_info('{table}')" : $"SELECT column_name FROM information_schema.columns WHERE table_name = '{table}'";
        var columns = await new SqlSession(connection, null).QueryAsync(read, r => r.GetString(0), CancellationToken.None);
        var values = columns.Select(c => c == "business_date" ? $"'{businessDate:yyyy-MM-dd}'" : c);
        command.CommandText = $"INSERT INTO {table} ({string.Join(", ", columns)}) SELECT {string.Join(", ", values)} FROM {table} WHERE business_id = '{Id(business)}' LIMIT 1";
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>An ID as this database writes it.</summary>
    public string Id(Guid id) => Kind == DatabaseKind.Sqlite ? id.ToString().ToUpperInvariant() : id.ToString();

    public async ValueTask DisposeAsync()
    {
        if (_folder is not null)
        {
            SqliteConnection.ClearPool(new SqliteConnection(AppConnection));
            _folder.Delete(recursive: true);
        }

        if (_server is not null) await _server.ReturnDatabaseAsync(OwnerConnection);
    }
}
