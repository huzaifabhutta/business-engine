using System.Security.Cryptography;
using Engine.Contracts.Commands;
using Engine.Contracts.Modules;

namespace Modules.SelfOrdering.Spots;

internal sealed class ReplaceCodeHandler : IModuleCommandHandler<ReplaceCode, string>
{
    public string Permission => SelfOrderingModule.ManageCodes;

    public bool ChangesSettings => true;

    public async Task<string> HandleAsync(ReplaceCode command, ModuleContext context, CancellationToken cancel)
    {
        var known = await SpotStore.FindAsync(command.SpotId, context.Tables, cancel).ConfigureAwait(false)
            ?? throw new CommandRefusedException("selfordering.spot-unknown", "There is no code for this yet.");
        var key = RandomNumberGenerator.GetBytes(SaveSpotHandler.KeyLength);
        await SpotStore.SaveAsync(known with { Key = key }, context.Tables, cancel).ConfigureAwait(false);
        return new SpotCode(context.BusinessId, context.SiteId, command.SpotId).Sign(key);
    }
}
