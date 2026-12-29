using Engine.Runtime.Calls;

namespace Engine.Runtime.Requests;

/// <summary>Everything that one phone or computer may see.</summary>
/// <param name="IsOpen">Whether the site takes orders now.</param>
/// <param name="Requests">What it asked for, and has not become an order.</param>
/// <param name="Orders">The orders that came of it.</param>
/// <param name="Calls">The calls from its place, also those that somebody took care of.</param>
public sealed record SenderView(bool IsOpen, IReadOnlyList<SentRequest> Requests, IReadOnlyList<SharedOrder> Orders, IReadOnlyList<KnownCall> Calls);
