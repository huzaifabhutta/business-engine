using System.Collections;
using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using QRCoder;

namespace Modules.SelfOrdering.Spots;

internal sealed class DrawCodesHandler : IModuleQueryHandler<DrawCodes, IReadOnlyList<DrawnCode>>
{
    /// <summary>Longer ones make a code with squares so small that old phones cannot read it.</summary>
    private const int LongestAddress = 200;

    public string Permission => SelfOrderingModule.ManageCodes;

    public async Task<IReadOnlyList<DrawnCode>> HandleAsync(DrawCodes query, ModuleContext context, CancellationToken cancel)
    {
        // Whoever reads the way of a phone could take its place, so only an encrypted page is printed. A trial on one computer has no way.
        if (query.Address.Length > LongestAddress || !Uri.TryCreate(query.Address, UriKind.Absolute, out var address) || address.Fragment.Length > 0
            || !(address.Scheme == Uri.UriSchemeHttps || (address.Scheme == Uri.UriSchemeHttp && address.IsLoopback)))
        {
            throw new CommandRefusedException("selfordering.address-invalid", "The page for guests needs an address that starts with https.");
        }

        var spots = (await SpotStore.ReadAsync(context.Tables, cancel).ConfigureAwait(false))
            .Where(s => s.Spot.IsActive && (query.SpotId is null || s.Spot.SpotId == query.SpotId)).ToArray();
        if (query.SpotId is not null && spots.Length == 0) throw new CommandRefusedException("selfordering.spot-unknown", "This place has no code.");
        using var generator = new QRCodeGenerator();
        return [.. spots.Select(Draw)];

        DrawnCode Draw(SpotKey spot)
        {
            var link = $"{query.Address}#{new SpotCode(context.BusinessId, context.SiteId, spot.Spot.SpotId).Sign(spot.Key)}";

            // A table gets wet and scratched. With this level, a seventh of the code can be gone.
            using var code = generator.CreateQrCode(link, QRCodeGenerator.ECCLevel.M);
            return new DrawnCode(spot.Spot.SpotId, spot.Spot.Name, link, [.. code.ModuleMatrix.Select(Write)]);
        }
    }

    private static string Write(BitArray row) => string.Concat(row.Cast<bool>().Select(isDark => isDark ? '1' : '0'));
}
