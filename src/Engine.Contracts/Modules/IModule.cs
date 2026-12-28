namespace Engine.Contracts.Modules;

/// <summary>A business type, sales channel or service on top of the engine.</summary>
public interface IModule
{
    /// <summary>The module's name in small letters. Its tables, permissions and reports start with it.</summary>
    string Name { get; }

    /// <summary>The module's own version.</summary>
    int Version { get; }

    /// <summary>The engine versions it works with. The program does not start with any other.</summary>
    EngineVersionRange Engine { get; }

    /// <summary>Tells the engine what the module adds.</summary>
    /// <param name="registry">Where to add it.</param>
    void Register(IModuleRegistry registry);
}
