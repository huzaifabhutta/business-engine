using System.Security.Cryptography;
using System.Text;
using Engine.Contracts.Calls;

namespace Engine.Runtime.Requests;

/// <summary>Everything about requests that concerns a site at one moment. What is missing has ended.</summary>
/// <param name="Requests">The requests, the oldest first.</param>
/// <param name="Version">Changes whenever the list does.</param>
public sealed record RequestList(IReadOnlyList<ListedRequest> Requests, string Version)
{
    /// <summary>Customers who wait for the staff, the longest wait first.</summary>
    public IReadOnlyList<CustomerCall> Calls { get; init; } = [];

    /// <summary>Makes the list that a site gets.</summary>
    /// <param name="requests">What the cloud has for it.</param>
    /// <param name="calls">Who waits for its staff.</param>
    /// <returns>The list.</returns>
    public static RequestList Create(IReadOnlyList<OrderRequest> requests, IReadOnlyList<CustomerCall> calls)
    {
        var text = string.Join(';', requests.Select(r => $"{r.Content.OrderId} {r.State}").Concat(calls.Select(c => $"{c.CallId}")));
        return new RequestList(
            [.. requests.Select(r => new ListedRequest(r.Content, r.RequestedAt, r.AnswerBy, r.State == RequestState.Accepted) { Sender = r.Sender })],
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))))
        {
            Calls = calls,
        };
    }
}
