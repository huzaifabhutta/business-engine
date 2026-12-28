using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Storage.Tests.Commands;

/// <summary>Saves something, but forgets the event.</summary>
internal sealed record SilentCommand : ICommand<bool>;

internal sealed class SilentCommandHandler : CommandHandler<SilentCommand, bool>
{
    public override string Permission => EnginePermissions.Everyone;

    protected override async Task<bool> HandleAsync(SilentCommand command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        await transaction.Counters.NextAsync("silent", cancel);
        await transaction.Audit.AddAsync(moment.Context, "silent.done", null, new { }, cancel);
        return true;
    }
}
