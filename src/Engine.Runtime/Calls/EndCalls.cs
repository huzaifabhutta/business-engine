using Engine.Contracts.Commands;

namespace Engine.Runtime.Calls;

/// <summary>Tells the cloud which calls the staff of a site took care of. Only the program in the cloud sends it. Returns how many were still open.</summary>
/// <param name="CallIds">The calls.</param>
public sealed record EndCalls(IReadOnlyList<Guid> CallIds) : ICommand<int>;
