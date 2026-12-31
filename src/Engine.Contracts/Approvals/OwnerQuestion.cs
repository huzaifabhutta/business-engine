namespace Engine.Contracts.Approvals;

/// <summary>A discount above the limit that the staff put to the owners, wherever they are.</summary>
/// <param name="QuestionId">Its ID.</param>
/// <param name="SubjectId">The order, or the sale if there is no order.</param>
/// <param name="Amount">The most that the customer need not pay, in rupees.</param>
/// <param name="Reason">Why.</param>
/// <param name="Place">Where the customer is, as the staff call it, or null.</param>
/// <param name="AskedBy">Who asks.</param>
/// <param name="AskedAt">When.</param>
/// <param name="EndsAt">After this moment, an answer does not count any more.</param>
/// <param name="State">What became of it.</param>
public sealed record OwnerQuestion(
    Guid QuestionId, Guid SubjectId, decimal Amount, string Reason, string? Place, string AskedBy, DateTimeOffset AskedAt, DateTimeOffset EndsAt,
    OwnerQuestionState State)
{
    /// <summary>What the order costs without the discount, or null if there is no order.</summary>
    public decimal? Total { get; init; }

    /// <summary>The owner who answered.</summary>
    public string? AnsweredBy { get; init; }
}
