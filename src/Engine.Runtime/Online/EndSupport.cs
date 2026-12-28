using Engine.Contracts.Commands;

namespace Engine.Runtime.Online;

/// <summary>An owner ends the permission of support. Visitors are out at once.</summary>
public sealed record EndSupport : ICommand<bool>;
