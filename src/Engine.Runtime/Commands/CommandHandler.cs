using Engine.Contracts.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Commands;

/// <summary>Carries out one type of command.</summary>
/// <typeparam name="TCommand">The type of command.</typeparam>
/// <typeparam name="TResult">What it returns.</typeparam>
public abstract class CommandHandler<TCommand, TResult> : ISiteCommandHandler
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
    public abstract string Permission { get; }

    /// <inheritdoc/>
    public virtual string? OtherPermission => null;

    /// <inheritdoc/>
    public virtual bool HasEvent => true;

    /// <inheritdoc/>
    public virtual bool ChangesSettings => false;

    /// <inheritdoc/>
    public async Task<object> SendAsync(IEngine engine, object command, CommandContext context, CancellationToken cancel) =>
        await engine.ExecuteAsync((TCommand)command, context, cancel).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<object> HandleAsync(object command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        await HandleAsync((TCommand)command, moment, transaction, cancel).ConfigureAwait(false);

    /// <summary>Carries out a command inside a transaction.</summary>
    /// <param name="command">The command.</param>
    /// <param name="moment">The checked device and person, the time and the settings.</param>
    /// <param name="transaction">Everything it saves goes through this.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The result.</returns>
    protected abstract Task<TResult> HandleAsync(
        TCommand command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel);
}
