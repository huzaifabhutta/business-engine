using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Modules;

/// <summary>Lets the engine carry out a command of a module, and records it.</summary>
/// <typeparam name="TCommand">The type of command.</typeparam>
/// <typeparam name="TResult">What it returns.</typeparam>
/// <param name="module">The name of the module.</param>
/// <param name="key">What it is switched by: the module, or a part of it.</param>
/// <param name="handler">The module's own handler.</param>
internal sealed class ModuleCommandAdapter<TCommand, TResult>(string module, string key, IModuleCommandHandler<TCommand, TResult> handler)
    : CommandHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>
    where TResult : notnull
{
    /// <summary>How the events and the activity log call it.</summary>
    public string Action { get; } = $"{module}.{JsonNamingPolicy.KebabCaseLower.ConvertName(typeof(TCommand).Name)}";

    /// <inheritdoc/>
    public override string Name => $"{module}.{typeof(TCommand).Name}";

    /// <inheritdoc/>
    public override string Permission => handler.Permission;

    /// <inheritdoc/>
    public override bool ChangesSettings => handler.ChangesSettings;

    /// <inheritdoc/>
    protected override async Task<TResult> HandleAsync(
        TCommand command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var changes = new ChangeNotes();
        var result = await ModuleRunner.RunAsync(
            moment.Modules.Find(key), (context, limit) => handler.HandleAsync(command, context, limit), moment, transaction, cancel, changes,
            handler.ChangesSettings)
            .ConfigureAwait(false);
        await transaction.Events.AddAsync(Action, moment, command, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, Action, null, changes.Details ?? command, cancel).ConfigureAwait(false);
        return result;
    }
}
