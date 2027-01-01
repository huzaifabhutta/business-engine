namespace Engine.Storage.Team;

/// <summary>The records of our own team. They are in the online database, where no program that customers reach can read them.</summary>
/// <param name="database">The online database, opened by the user that owns the tables.</param>
public sealed class TeamStore(PostgresDatabase database)
{
    /// <summary>Reads something.</summary>
    /// <typeparam name="T">What is read.</typeparam>
    /// <param name="work">Reads it.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>What was read.</returns>
    public Task<T> ReadAsync<T>(Func<TeamRecordsAccess, Task<T>> work, CancellationToken cancel) =>
        database.ReadAsync(Guid.Empty, Guid.Empty, session => work(new TeamRecordsAccess(session, cancel)), cancel);

    /// <summary>Changes something, completely or not at all. Changes wait for each other, so two people never overwrite one another.</summary>
    /// <typeparam name="T">What comes back.</typeparam>
    /// <param name="work">Changes it, and notes who did it.</param>
    /// <param name="cancel">Stops the work, and leaves everything as it was.</param>
    /// <returns>What the work returned.</returns>
    public Task<T> ChangeAsync<T>(Func<TeamRecordsAccess, Task<T>> work, CancellationToken cancel) =>
        database.WriteAsync(Guid.Empty, Guid.Empty, session => work(new TeamRecordsAccess(session, cancel)), cancel);
}
