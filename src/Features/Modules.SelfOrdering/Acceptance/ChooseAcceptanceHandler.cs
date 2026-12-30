using Engine.Contracts.Modules;

namespace Modules.SelfOrdering.Acceptance;

internal sealed class ChooseAcceptanceHandler : IModuleCommandHandler<ChooseAcceptance, bool>
{
    public string Permission => SelfOrderingModule.ManageCodes;

    public bool ChangesSettings => true;

    public async Task<bool> HandleAsync(ChooseAcceptance command, ModuleContext context, CancellationToken cancel)
    {
        await AcceptanceStore.SaveAsync(command.StaffSeeEachOrder, context.Tables, cancel).ConfigureAwait(false);
        return command.StaffSeeEachOrder;
    }
}
