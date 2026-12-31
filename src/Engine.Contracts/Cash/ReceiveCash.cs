using Engine.Contracts.Commands;

namespace Engine.Contracts.Cash;

/// <summary>Puts cash that somebody held into the drawer of this station. Returns what is still under their name.</summary>
/// <param name="UserId">Who gives it.</param>
/// <param name="Held">What the sender saw as the amount that this person holds. If that changed, nothing happens, so nothing is received twice.</param>
/// <param name="Received">What was counted.</param>
public sealed record ReceiveCash(Guid UserId, decimal Held, decimal Received) : ICommand<decimal>;
