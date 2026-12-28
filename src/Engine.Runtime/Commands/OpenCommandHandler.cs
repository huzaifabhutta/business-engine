using Engine.Contracts.Commands;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Commands;

/// <summary>
/// Carries out a command that nobody has to be signed in for. Only for starting a site and for asking to be approved,
/// so think twice before deriving from it.
/// </summary>
/// <typeparam name="TCommand">The type of command.</typeparam>
/// <typeparam name="TResult">What it returns.</typeparam>
public abstract class OpenCommandHandler<TCommand, TResult> : IOpenCommandHandler
    where TCommand : ICommand<TResult>
    where TResult : notnull
{
    /// <inheritdoc/>
    public Type CommandType => typeof(TCommand);

    /// <inheritdoc/>
    public async Task<object> HandleAsync(object command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel) =>
        await HandleAsync((TCommand)command, context, transaction, cancel).ConfigureAwait(false);

    /// <summary>Carries out a command inside a transaction.</summary>
    /// <param name="command">The command.</param>
    /// <param name="context">What the sender says about themselves. Nothing of it was checked.</param>
    /// <param name="transaction">Everything it saves goes through this.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The result.</returns>
    protected abstract Task<TResult> HandleAsync(
        TCommand command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel);
}
