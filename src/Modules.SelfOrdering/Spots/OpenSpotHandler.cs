using Engine.Contracts.Commands;
using Engine.Contracts.Modules;

namespace Modules.SelfOrdering.Spots;

internal sealed class OpenSpotHandler : IPublicQueryHandler<OpenSpot, Spot>
{
    public async Task<Spot> HandleAsync(OpenSpot query, ModuleContext context, CancellationToken cancel)
    {
        // One answer for everything that is wrong, so that nobody learns which spots exist.
        if (SpotCode.TryRead(query.Code, out var code) && await SpotStore.FindAsync(code.SpotId, context.Tables, cancel).ConfigureAwait(false) is { Spot.IsActive: true } known
            && new SpotCode(context.BusinessId, context.SiteId, code.SpotId).Matches(query.Code, known.Key))
        {
            return known.Spot;
        }

        throw new CommandRefusedException("selfordering.code-unknown", "This code is not in use any more. Please ask a member of staff.");
    }
}
