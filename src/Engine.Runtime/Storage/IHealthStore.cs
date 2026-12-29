using Engine.Core.Health;

namespace Engine.Runtime.Storage;

/// <summary>What is known about the site and its computer.</summary>
public interface IHealthStore
{
    /// <summary>Reads how the site is.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The condition of the site and of the computer that it has now.</returns>
    Task<SiteCondition> ReadAsync(CancellationToken cancel);
}
