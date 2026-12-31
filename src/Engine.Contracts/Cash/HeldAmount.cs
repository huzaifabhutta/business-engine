namespace Engine.Contracts.Cash;

/// <summary>Cash that a person holds and no drawer.</summary>
/// <param name="UserId">The person.</param>
/// <param name="Name">Their name.</param>
/// <param name="Amount">In rupees.</param>
/// <param name="OfferedAt">When they told the counter that they bring it, or null.</param>
public sealed record HeldAmount(Guid UserId, string Name, decimal Amount, DateTimeOffset? OfferedAt);
