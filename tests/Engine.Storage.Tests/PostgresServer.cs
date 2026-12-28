using System.Diagnostics;
using Engine.Storage.Schema;
using Engine.Storage.Sql;
using Npgsql;

[assembly: AssemblyFixture(typeof(Engine.Storage.Tests.PostgresServer))]

namespace Engine.Storage.Tests;

/// <summary>A private PostgreSQL for this test run. It cannot be reached over the network, and is removed afterwards.</summary>
public sealed class PostgresServer : IAsyncLifetime
{
    private const string Template = "engine_template";
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("engine-pg");
    private int _databases;

    public async ValueTask InitializeAsync()
    {
        var data = Path.Combine(_folder.FullName, "data");
        Run("initdb", "-D", data, "-U", "owner", "--auth=trust", "-E", "UTF8", "--no-sync");
        Run("pg_ctl", "-D", data, "-l", Path.Combine(_folder.FullName, "log"), "-w", "start",
            "-o", $"-c listen_addresses='' -k {_folder.FullName} -c fsync=off -c full_page_writes=off -c synchronous_commit=off -c wal_level=minimal -c max_wal_senders=0 -c max_wal_size=4GB -c autovacuum=off -c max_connections=200");

        await ExecuteAsync("postgres", $"CREATE DATABASE {Template}");
        await using (var connection = new NpgsqlConnection(ConnectionString(Template, "owner") + ";Pooling=false"))
        {
            await connection.OpenAsync();
            await StructureUpdater.UpdateAsync(connection, new PostgresDialect(), "engine", StructureStep.Engine, CancellationToken.None);
        }

        await ExecuteAsync("postgres", $"ALTER ROLE {PostgresDialect.Role} LOGIN");
    }

    public ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        Run("pg_ctl", "-D", Path.Combine(_folder.FullName, "data"), "-m", "immediate", "stop");

        _folder.Delete(recursive: true);
        return ValueTask.CompletedTask;
    }

    /// <summary>Creates an empty database, with or without the engine's structure.</summary>
    internal async Task<string> CreateDatabaseAsync(bool withStructure = true)
    {
        var name = $"test_{Interlocked.Increment(ref _databases)}";

        // Copying the files takes half as long as the usual way, which writes every page to the log first.
        var template = withStructure ? $" TEMPLATE {Template}" : string.Empty;
        await ExecuteAsync("postgres", $"CREATE DATABASE {name}{template} STRATEGY file_copy");
        return name;
    }

    /// <summary>Removes a database while other tests go on. At the end, all of them together would take longer than many tests.</summary>
    internal async Task DropDatabaseAsync(string connection)
    {
        var name = new NpgsqlConnectionStringBuilder(connection).Database;
        await ExecuteAsync("postgres", $"DROP DATABASE {name} WITH (FORCE)");
    }

    internal string ConnectionString(string database, string user) =>
        $"Host={_folder.FullName};Database={database};Username={user};Maximum Pool Size=20;Include Error Detail=true";

    private async Task ExecuteAsync(string database, string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString(database, "owner") + ";Pooling=false");
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static void Run(string program, params string[] arguments)
    {
        var start = new ProcessStartInfo(Path.Combine(BinFolder(), program)) { RedirectStandardOutput = false, RedirectStandardError = false };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        process.WaitForExit();
        if (process.ExitCode != 0) throw new InvalidOperationException($"{program} failed with exit code {process.ExitCode}.");
    }

    private static string BinFolder()
    {
        if (Environment.GetEnvironmentVariable("ENGINE_POSTGRES_BIN") is { Length: > 0 } chosen) return chosen;
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var bin = Path.Combine(folder.FullName, ".tools", "postgres", "bin");
            if (Directory.Exists(bin)) return bin;
        }

        throw new DirectoryNotFoundException("Run tools/get_postgres.sh first.");
    }
}
