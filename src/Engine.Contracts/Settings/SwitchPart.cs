using Engine.Contracts.Commands;

namespace Engine.Contracts.Settings;

/// <summary>Lets the business use a part, or not any more. Everything that it recorded stays. Returns the parts that are switched off now.</summary>
/// <param name="Part">Its name, as in <see cref="PartInfo"/>.</param>
/// <param name="IsOn">Whether to use it.</param>
public sealed record SwitchPart(string Part, bool IsOn) : ICommand<IReadOnlyList<string>>;
