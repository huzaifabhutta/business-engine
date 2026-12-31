using Engine.Runtime.Cash;

namespace Engine.Runtime.Storage;

/// <summary>All movements of cash at a site.</summary>
public interface ICashStore
{
    /// <summary>Adds a movement.</summary>
    /// <param name="entry">The movement.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is added.</returns>
    Task AddAsync(CashEntry entry, CancellationToken cancel);

    /// <summary>Reads the movements of one business day.</summary>
    /// <param name="businessDate">The day.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The movements of every holder.</returns>
    Task<IReadOnlyList<CashEntry>> ReadAsync(DateOnly businessDate, CancellationToken cancel);

    /// <summary>Reads the movements of a business day and of all days after it.</summary>
    /// <param name="first">The first day.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The movements of every holder, the first one first.</returns>
    Task<IReadOnlyList<CashEntry>> ReadSinceAsync(DateOnly first, CancellationToken cancel);

    /// <summary>Notes that somebody brings the cash that they hold.</summary>
    /// <param name="userId">The person.</param>
    /// <param name="at">When they said so.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task SaveOfferAsync(Guid userId, DateTimeOffset at, CancellationToken cancel);

    /// <summary>Forgets that somebody brings their cash, because it arrived.</summary>
    /// <param name="userId">The person.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is gone.</returns>
    Task RemoveOfferAsync(Guid userId, CancellationToken cancel);

    /// <summary>Finds when somebody said that they bring their cash.</summary>
    /// <param name="userId">The person.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The time, or null.</returns>
    Task<DateTimeOffset?> FindOfferAsync(Guid userId, CancellationToken cancel);
}
