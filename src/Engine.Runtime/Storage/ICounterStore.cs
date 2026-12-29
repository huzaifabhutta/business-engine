namespace Engine.Runtime.Storage;

/// <summary>Numbers that count up without gaps, for each site.</summary>
public interface ICounterStore
{
    /// <summary>Takes the next number. If the transaction is not committed, the number is not used up.</summary>
    /// <param name="name">What is counted.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>1 the first time.</returns>
    Task<long> NextAsync(string name, CancellationToken cancel);

    /// <summary>
    /// Finds what sets the numbers of this computer apart from those of the computers that the site had before. A restored backup does not know
    /// which numbers were given out after it was made, so a new computer never goes on with old ones.
    /// </summary>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A code that stays the same for this computer. It is empty for the first one of the site.</returns>
    Task<string> ReadNodeCodeAsync(CancellationToken cancel);
}
