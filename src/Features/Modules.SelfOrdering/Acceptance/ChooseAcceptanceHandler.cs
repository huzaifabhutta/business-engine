using Engine.Contracts.Commands;
using Engine.Contracts.Modules;

namespace Modules.SelfOrdering.Acceptance;

internal sealed class ChooseAcceptanceHandler : IModuleCommandHandler<ChooseAcceptance, bool>
{
    private const decimal Largest = 10_000_000;

    public string Permission => SelfOrderingModule.ManageCodes;

    public bool ChangesSettings => true;

    public async Task<bool> HandleAsync(ChooseAcceptance command, ModuleContext context, CancellationToken cancel)
    {
        // With zero, nothing would go through any more, and there is a choice for that already.
        if (command.MostAmount is <= 0 or > Largest || command.MostQuantity is <= 0 or > Largest)
            throw new CommandRefusedException("selfordering.limit-invalid", "A limit has to be more than zero.");
        await AcceptanceStore.SaveAsync(new Acceptance(command.StaffSeeEachOrder, command.MostAmount, command.MostQuantity), context.Tables, cancel).ConfigureAwait(false);
        return command.StaffSeeEachOrder;
    }
}
