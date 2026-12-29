using Engine.Runtime.Storage;

namespace Engine.Runtime.Items.Presentation;

/// <summary>Reads pictures for everyone who has a key, such as a customer who looks at what is offered.</summary>
/// <param name="database">The database.</param>
public sealed class PictureReader(IEngineDatabase database)
{
    /// <summary>Reads a picture.</summary>
    /// <param name="key">What stood in the address.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The JPEG, or null if there is none with this key now.</returns>
    public async Task<byte[]?> ReadAsync(string key, CancellationToken cancel)
    {
        if (PictureKey.TryRead(key) is not { } picture) return null;
        var transaction = await database.BeginReadAsync(picture.BusinessId, Guid.Empty, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
            return await transaction.Items.FindPictureAsync(picture, cancel).ConfigureAwait(false) is { } text ? Convert.FromBase64String(text) : null;
    }
}
