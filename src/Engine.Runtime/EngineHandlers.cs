using Engine.Runtime.Commands;
using Engine.Runtime.Items;
using Engine.Runtime.Settings;

namespace Engine.Runtime;

/// <summary>Everything the engine itself can carry out.</summary>
public static class EngineHandlers
{
    /// <summary>Creates one handler for each command.</summary>
    /// <returns>All handlers.</returns>
    public static IReadOnlyList<ICommandHandler> CreateAll() => [new ApplySettingsHandler(), new SaveItemHandler()];
}
