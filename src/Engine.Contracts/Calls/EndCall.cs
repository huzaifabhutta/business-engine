using Engine.Contracts.Commands;

namespace Engine.Contracts.Calls;

/// <summary>Somebody of the staff takes care of a call. It leaves all screens, and the customer sees that someone is coming.</summary>
/// <param name="CallId">The call.</param>
public sealed record EndCall(Guid CallId) : ICommand<bool>;
