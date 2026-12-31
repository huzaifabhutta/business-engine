using Engine.Runtime.Licences;

namespace Engine.Runtime.Storage;

/// <summary>The licence of the computer of a site. It never leaves this computer, and it is of no use on another one.</summary>
public interface ILicenceStore
{
    /// <summary>Reads it.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The licence, or null if there is none.</returns>
    Task<KeptLicence?> FindAsync(CancellationToken cancel);

    /// <summary>Takes the place of the one before.</summary>
    /// <param name="licence">The licence.</param>
    /// <param name="cancel">Stops saving.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task SaveAsync(KeptLicence licence, CancellationToken cancel);

    /// <summary>Notes how late it was already, so that nobody wins time with the clock.</summary>
    /// <param name="time">The time.</param>
    /// <param name="cancel">Stops saving.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task NoteTimeAsync(DateTimeOffset time, CancellationToken cancel);
}
