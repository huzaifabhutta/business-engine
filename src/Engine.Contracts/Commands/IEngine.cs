namespace Engine.Contracts.Commands;

/// <summary>The only way to change anything. The same command ID always returns the first result.</summary>
public interface IEngine
{
    /// <summary>Carries out one command completely, or not at all.</summary>
    /// <typeparam name="TResult">What the command returns.</typeparam>
    /// <param name="command">What to do.</param>
    /// <param name="context">Who asks, from where and when.</param>
    /// <param name="cancel">Stops the work if nothing has been saved yet.</param>
    /// <returns>The result, or the first result if the command was sent before.</returns>
    Task<TResult> ExecuteAsync<TResult>(
        ICommand<TResult> command, CommandContext context, CancellationToken cancel = default);
}
