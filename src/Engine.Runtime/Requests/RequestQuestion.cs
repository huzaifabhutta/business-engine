namespace Engine.Runtime.Requests;

/// <summary>What a site asks the cloud, again and again. It also proves that the site has contact.</summary>
/// <param name="Answers">What the staff said since the last time. The same answer can come again, for example after the connection broke.</param>
/// <param name="Known">The version of the list that the site has, or null for none. The cloud waits with its reply until there is another one.</param>
public sealed record RequestQuestion(IReadOnlyList<RequestAnswer> Answers, string? Known)
{
    /// <summary>The calls that the staff took care of, until the cloud does not list them any more.</summary>
    public IReadOnlyList<Guid> EndedCalls { get; init; } = [];
}
