using Engine.Runtime;

namespace Engine.Storage;

/// <summary>Creates version 7 IDs. They start with the time, so a database can add them quickly.</summary>
/// <param name="time">The clock.</param>
public sealed class SystemIdSource(TimeProvider time) : IIdSource
{
    /// <inheritdoc/>
    public Guid Create() => Guid.CreateVersion7(time.GetUtcNow());
}
