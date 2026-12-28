namespace Engine.Runtime.Storage;

/// <summary>The commands that were carried out.</summary>
public interface ICommandLog
{
    /// <summary>Finds a command that was carried out before.</summary>
    /// <param name="commandId">Its ID.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>Its fingerprint and result, or null.</returns>
    Task<(string Fingerprint, string ResultJson)?> FindAsync(Guid commandId, CancellationToken cancel);

    /// <summary>Adds a command.</summary>
    /// <param name="record">The command and its result.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is added.</returns>
    Task AddAsync(CommandRecord record, CancellationToken cancel);
}
