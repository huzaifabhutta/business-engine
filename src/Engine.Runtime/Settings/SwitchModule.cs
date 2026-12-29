using Engine.Contracts.Commands;

namespace Engine.Runtime.Settings;

/// <summary>Lets the business use a module, or not any more. Everything that it recorded stays. Returns the modules that are used now.</summary>
/// <param name="Module">The name of the module.</param>
/// <param name="IsOn">Whether to use it.</param>
public sealed record SwitchModule(string Module, bool IsOn) : ICommand<IReadOnlyList<string>>;
