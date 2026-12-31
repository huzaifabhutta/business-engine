using Engine.Contracts.Commands;
using Engine.Contracts.Security;

namespace Engine.Runtime.Online;

/// <summary>The computer of a branch sends the code of its owner. From then on, the cloud knows the key of this computer.</summary>
/// <param name="Code">What the owner typed.</param>
/// <param name="Key">The key that the computer made for itself.</param>
/// <param name="Modules">What the program on the computer has. The site must find all of its own there.</param>
public sealed record ConnectComputer(SecretText Code, SecretText Key, IReadOnlyList<string> Modules) : ICommand<ConnectedSite>;
