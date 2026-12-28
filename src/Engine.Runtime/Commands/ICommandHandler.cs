using Engine.Contracts.Commands;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Commands;

/// <summary>Carries out one type of command. Derive from <see cref="CommandHandler{TCommand, TResult}"/>.</summary>
public interface ICommandHandler
{
    /// <summary>The type it carries out.</summary>
    Type CommandType { get; }

    /// <summary>Carries out a command inside a transaction.</summary>
    /// <param name="command">The command.</param>
    /// <param name="context">Who sent it, from where and when.</param>
    /// <param name="transaction">Everything it saves goes through this.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The result.</returns>
    Task<object> HandleAsync(object command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel);
}
