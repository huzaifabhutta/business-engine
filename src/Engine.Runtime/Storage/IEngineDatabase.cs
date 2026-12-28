namespace Engine.Runtime.Storage;

/// <summary>Where the engine keeps its records.</summary>
public interface IEngineDatabase
{
    /// <summary>Starts a transaction. Only the command engine may do this, so that every change is a command.</summary>
    /// <param name="businessId">The only business whose records can be seen or added.</param>
    /// <param name="siteId">The site. Two changing transactions of one site never run at the same time.</param>
    /// <param name="cancel">Stops waiting.</param>
    /// <returns>The transaction. Without a commit, everything in it disappears.</returns>
    Task<IEngineTransaction> BeginAsync(Guid businessId, Guid siteId, CancellationToken cancel);

    /// <summary>Starts reading. It shows the data of one moment, waits for nobody, and the database refuses to write through it.</summary>
    /// <param name="businessId">The only business that can be seen.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="cancel">Stops waiting.</param>
    /// <returns>The transaction. Dispose it to end it.</returns>
    Task<IEngineTransaction> BeginReadAsync(Guid businessId, Guid siteId, CancellationToken cancel);
}
