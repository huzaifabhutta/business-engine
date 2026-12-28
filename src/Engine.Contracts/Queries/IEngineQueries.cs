namespace Engine.Contracts.Queries;

/// <summary>The way to ask the engine something. It never waits for a sale, and a sale never waits for it.</summary>
public interface IEngineQueries
{
    /// <summary>Answers one question.</summary>
    /// <typeparam name="TResult">The answer.</typeparam>
    /// <param name="query">What to find out.</param>
    /// <param name="context">Who asks, and from where.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The answer.</returns>
    Task<TResult> AskAsync<TResult>(IQuery<TResult> query, QueryContext context, CancellationToken cancel = default);
}
