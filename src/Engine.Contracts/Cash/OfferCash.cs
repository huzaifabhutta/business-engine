using Engine.Contracts.Commands;

namespace Engine.Contracts.Cash;

/// <summary>Tells the counters that somebody brings the cash that they hold. It stays under their name until a counter has received it. Returns the amount.</summary>
public sealed record OfferCash : ICommand<decimal>;
