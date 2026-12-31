using Engine.Contracts.Commands;

namespace Engine.Contracts.Modules;

/// <summary>Carries out a command of a module. The engine checks the permission first, and writes the audit entry.</summary>
/// <typeparam name="TCommand">The type of command.</typeparam>
/// <typeparam name="TResult">What it returns.</typeparam>
public interface IModuleCommandHandler<in TCommand, TResult>
    where TCommand : ICommand<TResult>
    where TResult : notnull
{
    /// <summary>What the sender must be allowed to do: a permission of the engine or of this module.</summary>
    string Permission { get; }

    /// <summary>Whether it only changes tables that were named in <see cref="IModuleRegistry.AddSettings"/>. Only then it can also be sent in the cloud.</summary>
    bool ChangesSettings => false;

    /// <summary>Whether the activity log shows it only to people who have the permission themselves.</summary>
    bool IsPrivate => false;

    /// <summary>Carries out a command. Throw a <see cref="CommandRefusedException"/> to refuse it.</summary>
    /// <param name="command">The command.</param>
    /// <param name="context">Who, where, when, and the module's own tables.</param>
    /// <param name="cancel">Set when the time limit for modules has passed.</param>
    /// <returns>The result.</returns>
    Task<TResult> HandleAsync(TCommand command, ModuleContext context, CancellationToken cancel);
}
