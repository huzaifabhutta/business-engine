using System.Security.Cryptography;
using System.Text;
using Engine.Contracts.Calls;
using Engine.Runtime.Approvals;

namespace Engine.Runtime.Requests;

/// <summary>Everything about requests that concerns a site at one moment. What is missing has ended.</summary>
/// <param name="Requests">The requests, the oldest first.</param>
/// <param name="Version">Changes whenever the list does.</param>
public sealed record RequestList(IReadOnlyList<ListedRequest> Requests, string Version)
{
    /// <summary>Customers who wait for the staff, the longest wait first.</summary>
    public IReadOnlyList<CustomerCall> Calls { get; init; } = [];

    /// <summary>What the owners said to questions that wait at the site.</summary>
    public IReadOnlyList<OwnerAnswer> OwnerAnswers { get; init; } = [];

    /// <summary>Makes the list that a site gets.</summary>
    /// <param name="requests">What the cloud has for it.</param>
    /// <param name="calls">Who waits for its staff.</param>
    /// <param name="answers">What the owners said.</param>
    /// <returns>The list.</returns>
    public static RequestList Create(IReadOnlyList<OrderRequest> requests, IReadOnlyList<CustomerCall> calls, IReadOnlyList<OwnerAnswer> answers)
    {
        var text = string.Join(';', requests.Select(r => $"{r.Content.OrderId} {r.State}").Concat(calls.Select(c => $"{c.CallId}")).Concat(answers.Select(a => $"{a.QuestionId} {a.State}")));
        return new RequestList(
            [.. requests.Select(r => new ListedRequest(r.Content, r.RequestedAt, r.AnswerBy, r.State == RequestState.Accepted) { Sender = r.Sender })],
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))))
        {
            Calls = calls,
            OwnerAnswers = answers,
        };
    }
}
