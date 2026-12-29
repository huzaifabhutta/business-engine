using Engine.Contracts.Commands;

namespace App.Site.Sharing;

/// <summary>Lets tablets and other computers in the building connect, or only this computer again.</summary>
/// <param name="IsOn">Whether they may.</param>
public sealed record ShareOverNetwork(bool IsOn) : ICommand<bool>;
