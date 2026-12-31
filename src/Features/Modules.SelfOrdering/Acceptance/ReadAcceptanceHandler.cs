using Engine.Contracts.Modules;

namespace Modules.SelfOrdering.Acceptance;

internal sealed class ReadAcceptanceHandler : IModuleQueryHandler<ReadAcceptance, Acceptance>
{
    public string Permission => SelfOrderingModule.ManageCodes;

    public Task<Acceptance> HandleAsync(ReadAcceptance query, ModuleContext context, CancellationToken cancel) => AcceptanceStore.ReadAsync(context.Tables, cancel);
}
