using Engine.Contracts.Calls;
using Engine.Contracts.Commands;

namespace Engine.Runtime.Requests;

/// <summary>
/// Brings the list of the cloud to the site, with the calls of customers. New requests wait for the staff from then on, accepted ones become orders, and those that are missing
/// are forgotten. The same list can come again and changes nothing more. Returns how many orders were created.
/// </summary>
/// <param name="Requests">Everything that the cloud has for the site.</param>
public sealed record ReceiveRequests(IReadOnlyList<ListedRequest> Requests) : ICommand<int>
{
    /// <summary>Every customer who waits for the staff.</summary>
    public IReadOnlyList<CustomerCall> Calls { get; init; } = [];
}
