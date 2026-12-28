using Engine.Contracts.Commands;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Commands;

/// <summary>Carries out a command that nobody has to be signed in for.</summary>
public interface IOpenCommandHandler : ICommandHandler
{
    /// <summary>Carries out a command inside a transaction.</summary>
    /// <param name="command">The command.</param>
    /// <param name="context">What the sender says about themselves. Nothing of it was checked.</param>
    /// <param name="transaction">Everything it saves goes through this.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The result.</returns>
    Task<object> HandleAsync(object command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel);
}
