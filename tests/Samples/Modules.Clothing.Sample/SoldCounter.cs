using System.Text.Json;
using Engine.Contracts.Events;
using Engine.Contracts.Modules;

namespace Modules.Clothing.Sample;

/// <summary>Counts how many were sold of each size and colour.</summary>
internal sealed class SoldCounter(int sign) : IEventReaction
{
    public async Task ReactAsync(EventEnvelope engineEvent, ModuleContext context, CancellationToken cancel)
    {
        using var payload = JsonDocument.Parse(engineEvent.PayloadJson);
        foreach (var line in payload.RootElement.GetProperty("lines").EnumerateArray())
        {
            if (line.GetProperty("variantId").GetString() is not { } variant) continue;
            var quantity = decimal.Parse(line.GetProperty("quantity").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
            await context.Tables.ExecuteAsync(
                "UPDATE clothing_variants SET sold_thousandths = sold_thousandths + @change WHERE business_id = @business AND variant_id = @variant",
                cancel, ("change", (long)(sign * quantity * 1000)), ("variant", Guid.Parse(variant))).ConfigureAwait(false);
        }
    }
}
