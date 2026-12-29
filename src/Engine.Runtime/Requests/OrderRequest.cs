using Engine.Contracts.Orders;

namespace Engine.Runtime.Requests;

/// <summary>An order that begins in the cloud. It belongs to the cloud until the site accepts it.</summary>
/// <param name="Content">What the customer wants.</param>
/// <param name="State">What became of it, as it was saved. Ask <see cref="StateAt"/> for what to tell anybody.</param>
/// <param name="RequestedAt">When it was asked for.</param>
/// <param name="AnswerBy">An answer only counts before this moment.</param>
/// <param name="EndedAt">When it was answered or withdrawn.</param>
/// <param name="Reason">Why the site does not make it.</param>
public sealed record OrderRequest(
    OrderDraft Content, RequestState State, DateTimeOffset RequestedAt, DateTimeOffset AnswerBy, DateTimeOffset? EndedAt, string? Reason)
{
    /// <summary>What the phone or computer of the customer is known by, or null.</summary>
    public string? Sender { get; init; }

    /// <summary>How long a site has to answer.</summary>
    public static readonly TimeSpan AnswerWithin = TimeSpan.FromMinutes(5);

    /// <summary>After this time without contact, a site is closed for orders over the internet.</summary>
    public static readonly TimeSpan LongestSilence = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Between the last moment for an answer and the moment when the customer is told. An answer that was just in time can so never follow
    /// after somebody heard that there was none, also when the clock of the cloud is set back a little.
    /// </summary>
    public static readonly TimeSpan Margin = TimeSpan.FromSeconds(5);

    /// <summary>What became of it, also if nobody answered.</summary>
    /// <param name="now">The time on the clock of the cloud.</param>
    /// <returns>The state. After one that is not <see cref="RequestState.Requested"/>, there never comes another.</returns>
    public RequestState StateAt(DateTimeOffset now) => State == RequestState.Requested && now >= AnswerBy + Margin ? RequestState.TimedOut : State;
}
