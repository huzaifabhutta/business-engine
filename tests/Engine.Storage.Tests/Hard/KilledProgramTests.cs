using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Data.Sqlite;

namespace Engine.Storage.Tests.Hard;

public sealed class KilledProgramTests(PostgresServer server)
{
    private const int KillsNeeded = 1_000;

    [Fact]
    [Trait("Speed", "Slow")]
    public async Task A_program_killed_during_a_sale_never_loses_or_half_saves_one()
    {
        // Each worker has its own database, which lives through many kills.
        var workers = Math.Clamp(Environment.ProcessorCount - 2, 1, 8);
        var killsEach = (KillsNeeded + workers - 1) / workers;
        var results = await Task.WhenAll(Enumerable.Range(1, workers).Select(seed => Task.Run(() => KillManyTimesAsync(killsEach, new Random(seed)))));

        Assert.True(results.Sum(r => r.Kills) >= KillsNeeded);
        // Without both outcomes, the kills did not reach the moments that matter.
        Assert.True(results.Sum(r => r.Undone) > 0, "No kill came before the save.");
        TestContext.Current.SendDiagnosticMessage(
            $"{results.Sum(r => r.Kills)} kills, {results.Sum(r => r.Undone)} sales undone, {results.Sum(r => r.SavedUnconfirmed)} saved just before the kill");
    }

    private async Task<(int Kills, int Undone, int SavedUnconfirmed)> KillManyTimesAsync(int kills, Random random)
    {
        await using var database = await RawDatabase.CreateAsync(DatabaseKind.Sqlite, server);
        string[] arguments = [Loop, database.AppConnection, $"{Guid.NewGuid()}", $"{Guid.NewGuid()}", $"{Guid.NewGuid()}"];
        var confirmed = new HashSet<Guid>();
        var (done, undone, savedUnconfirmed) = (0, 0, 0);

        while (done < kills)
        {
            var (newlyConfirmed, interrupted) = await RunAndKillAsync(arguments, random);
            confirmed.UnionWith(newlyConfirmed);
            var saved = await CheckAsync(database, confirmed);

            // A kill between two sales proves nothing, so only kills during a sale are counted.
            if (interrupted is not { } sale) continue;
            done++;
            if (saved.Contains(sale)) savedUnconfirmed++;
            else undone++;
        }

        return (done, undone, savedUnconfirmed);
    }

    /// <summary>Lets the program sell for a moment and kills it.</summary>
    /// <returns>The sales it confirmed, and the one it was working on.</returns>
    private static async Task<(List<Guid> Confirmed, Guid? Interrupted)> RunAndKillAsync(string[] arguments, Random random)
    {
        using var program = Process.Start(new ProcessStartInfo(Dotnet, arguments) { RedirectStandardOutput = true })!;
        var confirmed = new List<Guid>();
        Guid? working = null;

        void Read(string line)
        {
            var words = line.Split(' ');
            if (words[0] == "started")
            {
                working = Guid.Parse(words[1]);
            }
            else
            {
                confirmed.Add(Guid.Parse(words[1]));
                working = null;
            }
        }

        Read(await program.StandardOutput.ReadLineAsync() ?? throw new InvalidOperationException("The sale loop did not start."));

        // The first sale is slow and the later ones are fast, so the kills are spread over both.
        var wait = TimeSpan.FromMilliseconds(random.NextDouble() * (random.Next(2) == 0 ? 60 : 200));
        var killed = Task.Delay(wait).ContinueWith(_ => program.Kill(), TaskScheduler.Default);
        while (await program.StandardOutput.ReadLineAsync() is { } line)
        {
            // The last line may be cut off by the kill.
            if (line.Length == (line[0] == 's' ? "started " : "confirmed ").Length + 36) Read(line);
        }

        await killed;
        await program.WaitForExitAsync();
        return (confirmed, working);
    }

    /// <summary>Opens the database as the next start would, and checks every sale in it.</summary>
    private static async Task<HashSet<Guid>> CheckAsync(RawDatabase database, HashSet<Guid> confirmed)
    {
        Assert.Equal("ok", await database.ReadAsync<string>("PRAGMA integrity_check"));

        await using var connection = (SqliteConnection)await database.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT document_id FROM documents";
        await using var reader = await command.ExecuteReaderAsync();
        var saved = new HashSet<Guid>();
        while (await reader.ReadAsync()) saved.Add(reader.GetGuid(0));
        Assert.Subset(saved, confirmed);

        // Every sale has all its lines and payments, its command and its event, and no number is missing.
        const string Wrong =
            """
            SELECT
              (SELECT COUNT(*) FROM documents d WHERE 10 <> (SELECT COUNT(*) FROM document_lines l WHERE l.document_id = d.document_id)
                OR net_paisa <> (SELECT SUM(net_paisa) FROM document_lines l WHERE l.document_id = d.document_id)
                OR net_paisa + tax_paisa <> (SELECT SUM(amount_paisa) FROM document_payments p WHERE p.document_id = d.document_id)
                OR NOT EXISTS (SELECT 1 FROM commands c WHERE c.command_id = d.document_id))
              + (SELECT COUNT(*) FROM documents) - (SELECT COUNT(*) FROM commands)
              + ABS((SELECT COUNT(*) FROM documents) - (SELECT COUNT(*) FROM events WHERE type = 'sale.completed'))
              + ABS((SELECT COUNT(*) FROM documents) - COALESCE((SELECT MAX(CAST(substr(invoice_number, -6) AS INTEGER)) FROM documents), 0))
              + ABS((SELECT COUNT(*) FROM events) - COALESCE((SELECT MAX(sequence) FROM events), 0))
            """;
        Assert.Equal(0, await database.ReadAsync<int>(Wrong));
        return saved;
    }

    private static string Loop => Path.Combine(AppContext.BaseDirectory, "..", "..", "SaleLoop.Sample", "debug", "SaleLoop.Sample.dll");

    private static string Dotnet => Path.Combine(
        RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..", OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
}
