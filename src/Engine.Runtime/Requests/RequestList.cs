using System.Security.Cryptography;
using System.Text;

namespace Engine.Runtime.Requests;

/// <summary>Everything about requests that concerns a site at one moment. What is missing has ended.</summary>
/// <param name="Requests">The requests, the oldest first.</param>
/// <param name="Version">Changes whenever the list does.</param>
public sealed record RequestList(IReadOnlyList<ListedRequest> Requests, string Version)
{
    /// <summary>Makes the list that a site gets.</summary>
    /// <param name="requests">What the cloud has for it.</param>
    /// <returns>The list.</returns>
    public static RequestList Create(IReadOnlyList<OrderRequest> requests)
    {
        var text = string.Join(';', requests.Select(r => $"{r.Content.OrderId} {r.State}"));
        return new RequestList(
            [.. requests.Select(r => new ListedRequest(r.Content, r.RequestedAt, r.AnswerBy, r.State == RequestState.Accepted) { Sender = r.Sender })],
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))));
    }
}
