using Engine.Contracts.Modules;

namespace Engine.Runtime.Modules;

/// <summary>What a module said about its change.</summary>
internal sealed class ChangeNotes : IChangeNotes
{
    /// <summary>Null when the module said nothing.</summary>
    public object? Details { get; private set; }

    /// <inheritdoc/>
    public void Note(object? before, object? now) => Details = new { before, now };
}
