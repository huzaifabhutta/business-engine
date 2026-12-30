using Engine.Contracts.Commands;
using Engine.Contracts.Modules;

namespace Modules.SelfOrdering.Spots;

internal sealed class OpenSpotHandler : IPublicQueryHandler<OpenSpot, Spot>
{
    public async Task<Spot> HandleAsync(OpenSpot query, ModuleContext context, CancellationToken cancel)
    {
        // One answer for everything that is wrong, so that nobody learns which spots exist. A spot of a part that is switched off is no spot now.
        if (SpotCode.TryRead(query.Code, out var code) && await SpotStore.FindAsync(code.SpotId, context.Tables, cancel).ConfigureAwait(false) is { Spot.IsActive: true } known
            && new SpotCode(context.BusinessId, context.SiteId, code.SpotId).Matches(query.Code, known.Key)
            && !known.Spot.Attributes.Keys.Any(context.SleepingAttributes.Contains))
        {
            return known.Spot;
        }

        throw new CommandRefusedException("selfordering.code-unknown", "This code is no longer valid. Ask the staff.");
    }
}
