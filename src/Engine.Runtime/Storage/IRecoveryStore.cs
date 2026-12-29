using Engine.Runtime.Recovery;

namespace Engine.Runtime.Storage;

/// <summary>Puts records of another computer of the same site among those that are here.</summary>
public interface IRecoveryStore
{
    /// <summary>Adds what is missing, and changes nothing that was finished or changed here.</summary>
    /// <param name="records">The records.</param>
    /// <param name="today">The open business day, for records whose own day is already closed here.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>What was added.</returns>
    Task<RecoveredRecords> AddAsync(UnsentRecords records, DateOnly today, CancellationToken cancel);
}
