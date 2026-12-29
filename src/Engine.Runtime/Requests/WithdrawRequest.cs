using Engine.Contracts.Commands;

namespace Engine.Runtime.Requests;

/// <summary>The customer does not want the order any more. Returns what became of it, which can also be that the site was faster.</summary>
/// <param name="OrderId">The order.</param>
public sealed record WithdrawRequest(Guid OrderId) : ICommand<RequestState>
{
    /// <summary>What the phone or computer is known by that wants it. Null if the program itself does.</summary>
    public string? Sender { get; init; }
}
