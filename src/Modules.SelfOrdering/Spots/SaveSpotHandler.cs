using System.Security.Cryptography;
using Engine.Contracts.Commands;
using Engine.Contracts.Modules;

namespace Modules.SelfOrdering.Spots;

internal sealed class SaveSpotHandler : IModuleCommandHandler<SaveSpot, string>
{
    public const int KeyLength = 32;

    private const int LongestName = 60;

    public string Permission => SelfOrderingModule.ManageCodes;

    public bool ChangesSettings => true;

    public async Task<string> HandleAsync(SaveSpot command, ModuleContext context, CancellationToken cancel)
    {
        var spot = command.Spot with { Name = command.Spot.Name.Trim() };
        if (spot.Name.Length is 0 or > LongestName) throw new CommandRefusedException("selfordering.name-invalid", $"Please give a name of at most {LongestName} letters.");
        if (string.IsNullOrWhiteSpace(spot.Channel)) throw new CommandRefusedException("selfordering.channel-missing", "Orders from here need a channel.");

        // The key stays, so that a new name does not make the printed code worthless.
        var key = (await SpotStore.FindAsync(spot.SpotId, context.Tables, cancel).ConfigureAwait(false))?.Key ?? RandomNumberGenerator.GetBytes(KeyLength);
        if (await SpotStore.SaveAsync(new SpotKey(spot, key), context.Tables, cancel).ConfigureAwait(false) == 0)
            throw new CommandRefusedException("selfordering.spot-elsewhere", "This belongs to another site.");
        return new SpotCode(context.BusinessId, context.SiteId, spot.SpotId).Sign(key);
    }
}
