namespace Engine.Runtime.Storage;

/// <summary>Numbers that count up without gaps, for each site.</summary>
public interface ICounterStore
{
    /// <summary>Takes the next number. If the transaction is not committed, the number is not used up.</summary>
    /// <param name="name">What is counted.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>1 the first time.</returns>
    Task<long> NextAsync(string name, CancellationToken cancel);
}
