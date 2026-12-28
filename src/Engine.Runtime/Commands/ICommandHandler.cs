using Engine.Contracts.Commands;

namespace Engine.Runtime.Commands;

/// <summary>Carries out one type of command. Derive from <see cref="CommandHandler{TCommand, TResult}"/>.</summary>
public interface ICommandHandler
{
    /// <summary>The type it carries out.</summary>
    Type CommandType { get; }

    /// <summary>What the command returns.</summary>
    Type ResultType { get; }

    /// <summary>The name that other programs use for the command. Commands of modules start with the module's name.</summary>
    string Name { get; }

    /// <summary>Sends a command whose type is only known while the program runs, such as one from the network.</summary>
    /// <param name="engine">Carries it out.</param>
    /// <param name="command">A command of this type.</param>
    /// <param name="context">Who sends it, and from where.</param>
    /// <param name="cancel">Stops waiting.</param>
    /// <returns>The result.</returns>
    Task<object> SendAsync(IEngine engine, object command, CommandContext context, CancellationToken cancel);
}
