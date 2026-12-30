using Engine.Contracts.Modules;

namespace Modules.SelfOrdering.Acceptance;

internal sealed class ReadAcceptanceHandler : IModuleQueryHandler<ReadAcceptance, bool>
{
    public string Permission => SelfOrderingModule.ManageCodes;

    public Task<bool> HandleAsync(ReadAcceptance query, ModuleContext context, CancellationToken cancel) => AcceptanceStore.ReadAsync(context.Tables, cancel);
}
