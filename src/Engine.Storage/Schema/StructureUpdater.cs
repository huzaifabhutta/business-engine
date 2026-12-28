using System.Data.Common;
using Engine.Storage.Sql;

namespace Engine.Storage.Schema;

/// <summary>Brings a database to the newest structure. Each step runs once, completely or not at all.</summary>
internal static class StructureUpdater
{
    /// <summary>Runs the steps that this database does not have yet.</summary>
    /// <param name="connection">An open connection that may change the structure.</param>
    /// <param name="dialect">The kind of database.</param>
    /// <param name="component">The engine or the module that owns the steps.</param>
    /// <param name="steps">All steps, in order.</param>
    /// <param name="cancel">Stops between steps.</param>
    public static async Task UpdateAsync(
        DbConnection connection, SqlDialect dialect, string component, IReadOnlyList<StructureStep> steps, CancellationToken cancel)
    {
        var setup = new SqlSession(connection, null);
        if (dialect.Prepare.Length > 0) await setup.ExecuteAsync(dialect.Prepare, cancel).ConfigureAwait(false);
        await setup.ExecuteAsync(
            """
            CREATE TABLE IF NOT EXISTS structure_steps (
              component TEXT NOT NULL, number BIGINT NOT NULL, name TEXT NOT NULL, checksum TEXT NOT NULL,
              PRIMARY KEY (component, number))
            """,
            cancel).ConfigureAwait(false);

        var known = (await setup.QueryAsync(
            "SELECT number, checksum FROM structure_steps WHERE component = @component",
            r => (Number: r.GetInt64(0), Checksum: r.GetString(1)), cancel, ("component", component)).ConfigureAwait(false))
            .ToDictionary(s => s.Number, s => s.Checksum);

        if (known.Keys.Any(n => n > steps.Count))
            throw new InvalidOperationException($"The database is newer than this program ({component}). Update the program first.");

        foreach (var step in steps)
        {
            if (!known.TryGetValue(step.Number, out var checksum))
                await RunAsync(connection, dialect, component, step, cancel).ConfigureAwait(false);
            else if (checksum != step.Checksum)
                throw new InvalidOperationException($"Structure step {step.Number} of {component} was changed after it was used. Add a new step instead.");
        }
    }

    private static async Task RunAsync(
        DbConnection connection, SqlDialect dialect, string component, StructureStep step, CancellationToken cancel)
    {
        var transaction = await connection.BeginTransactionAsync(cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            var session = new SqlSession(connection, transaction);
            await session.ExecuteAsync(step.For(dialect), cancel).ConfigureAwait(false);
            await session.ExecuteAsync(
                "INSERT INTO structure_steps (component, number, name, checksum) VALUES (@component, @number, @name, @checksum)",
                cancel, ("component", component), ("number", (long)step.Number), ("name", step.Name), ("checksum", step.Checksum))
                .ConfigureAwait(false);
            await transaction.CommitAsync(cancel).ConfigureAwait(false);
        }
    }
}
