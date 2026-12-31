using Engine.Contracts.Queries;

namespace Engine.Runtime.Online;

/// <summary>Whether the computer of this site is connected.</summary>
public sealed record ReadConnection : IQuery<ConnectionInfo>;
