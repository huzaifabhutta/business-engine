using Engine.Contracts.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Commands;

/// <summary>
/// Carries out a command that the program sends to itself, such as an order that arrives from the cloud. Modules react to it as to any other,
/// but no person is behind it and no permission is checked.
/// </summary>
/// <typeparam name="TCommand">The type of command.</typeparam>
/// <typeparam name="TResult">What it returns.</typeparam>
public abstract class ProgramCommandHandler<TCommand, TResult> : IProgramCommandHandler
    where TCommand : ICommand<TResult>
    where TResult : notnull
{
    /// <inheritdoc/>
    public Type CommandType => typeof(TCommand);

    /// <inheritdoc/>
    public Type ResultType => typeof(TResult);

    /// <inheritdoc/>
    public virtual string Name => typeof(TCommand).Name;

    /// <inheritdoc/>
    public async Task<object> SendAsync(IEngine engine, object command, CommandContext context, CancellationToken cancel) =>
        await engine.ExecuteAsync((TCommand)command, context, cancel).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<object> HandleAsync(object command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        await HandleAsync((TCommand)command, moment, transaction, cancel).ConfigureAwait(false);

    /// <summary>Carries out a command inside a transaction.</summary>
    /// <param name="command">The command.</param>
    /// <param name="moment">The time and the settings. Instead of a person, it names the program.</param>
    /// <param name="transaction">Everything it saves goes through this.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The result.</returns>
    protected abstract Task<TResult> HandleAsync(TCommand command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel);
}
