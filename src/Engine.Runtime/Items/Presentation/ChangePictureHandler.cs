using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Items.Presentation;

/// <summary>Carries out <see cref="ChangePicture"/>.</summary>
public sealed class ChangePictureHandler : CommandHandler<ChangePicture, ItemDescription>
{
    /// <summary>In bytes. Enough for a phone, and a whole page of them still loads over a slow connection.</summary>
    public const int LargestPicture = 80_000;

    /// <summary>All settings of a business have to fit into one answer of the cloud when a computer is replaced.</summary>
    private const int MostPictures = 500;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    public override bool ChangesSettings => true;

    /// <inheritdoc/>
    protected override async Task<ItemDescription> HandleAsync(
        ChangePicture command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var picture = command.Jpeg is null ? null : Read(command.Jpeg);
        var before = await DescriptionReader.RequireAsync(command.ItemId, transaction, cancel).ConfigureAwait(false);
        if (picture is not null && before.PictureKey is null && await transaction.Items.CountPicturesAsync(cancel).ConfigureAwait(false) >= MostPictures)
            throw new RefusedException("item.pictures-full", $"There is room for {MostPictures} pictures. Please remove one first.");

        var key = picture is null ? null : PictureKey.Create(moment.Context.BusinessId, command.ItemId, picture).Text;
        await transaction.Items.SavePictureAsync(command.ItemId, key, picture is null ? null : Convert.ToBase64String(picture), cancel).ConfigureAwait(false);

        // The key says which picture it was. The picture itself would make the log many times longer.
        var after = before with { PictureKey = key };
        await transaction.Events.AddAsync("item.picture-changed", moment, after, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "item.picture-changed", command.ItemId, new { before = before.PictureKey, after = key }, cancel).ConfigureAwait(false);
        return after;
    }

    private static byte[] Read(string text)
    {
        // Four letters are three bytes. The rest is only decoded when it can fit.
        var bytes = new byte[LargestPicture + 3];
        if (text.Length / 4 * 3 > bytes.Length || (Convert.TryFromBase64String(text, bytes, out var size) && size > LargestPicture))
            throw new RefusedException("item.picture-large", "The picture is too large.");
        return Convert.TryFromBase64String(text, bytes, out var count) && bytes.AsSpan(0, count).StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])
            ? bytes[..count]
            : throw new RefusedException("item.picture-unreadable", "This is not a picture of the kind JPEG.");
    }
}
