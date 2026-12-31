using Engine.Runtime.Approvals;

namespace Engine.Runtime.Storage;

/// <summary>What the staff of a site put to the owners, and in the cloud also what the owners said.</summary>
public interface IQuestionStore
{
    /// <summary>Adds a question or saves what became of it.</summary>
    /// <param name="question">The question.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task SaveAsync(KeptQuestion question, CancellationToken cancel);

    /// <summary>Finds a question of this site.</summary>
    /// <param name="questionId">Its ID.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The question, or null.</returns>
    Task<KeptQuestion?> FindAsync(Guid questionId, CancellationToken cancel);

    /// <summary>Reads the questions of this site that nobody closed. The time of some of them can be over.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The questions, the oldest first.</returns>
    Task<IReadOnlyList<KeptQuestion>> ReadWaitingAsync(CancellationToken cancel);

    /// <summary>Reads the same for every site of the business, each with its order as the cloud has it.</summary>
    /// <param name="now">What ended before this moment is left out.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>What an owner can still answer, the oldest first.</returns>
    Task<IReadOnlyList<(Guid SiteId, KeptQuestion Question)>> ReadOpenOfAllAsync(DateTimeOffset now, CancellationToken cancel);

    /// <summary>Notes in the cloud what an owner said.</summary>
    /// <param name="answer">The answer.</param>
    /// <param name="at">The time.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>False if somebody had answered before.</returns>
    Task<bool> AnswerAsync(OwnerAnswer answer, DateTimeOffset at, CancellationToken cancel);

    /// <summary>Reads in the cloud what the owners said to the questions that still wait at this site.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The answers.</returns>
    Task<IReadOnlyList<OwnerAnswer>> ReadAnswersAsync(CancellationToken cancel);
}
