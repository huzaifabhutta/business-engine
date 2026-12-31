using Engine.Contracts.Commands;

namespace Engine.Runtime.Online;

/// <summary>An owner asks for the code that connects the computer of this site. An older code ends.</summary>
public sealed record CreateConnectionCode : ICommand<ConnectionCode>;
