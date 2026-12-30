namespace Engine.Contracts.Reports;

/// <summary>One exception, as reports see it.</summary>
/// <param name="SiteId">The site.</param>
/// <param name="BusinessDate">The business day it counts towards.</param>
/// <param name="OperatorId">Who did it.</param>
/// <param name="OperatorName">Their name on that day.</param>
/// <param name="Kind">What it was.</param>
/// <param name="Amount">How much money it was about. Zero for receipts.</param>
/// <param name="SubjectId">The sale, credit note or order.</param>
/// <param name="Reason">Why, if someone had to say it.</param>
public sealed record ExceptionRecord(
    Guid SiteId, DateOnly BusinessDate, Guid OperatorId, string OperatorName, ExceptionKind Kind, decimal Amount, Guid SubjectId, string? Reason)
{
    /// <summary>Who allowed it, if the operator could not do it alone.</summary>
    public Guid? ApproverId { get; init; }

    /// <summary>Their name on that day.</summary>
    public string? ApproverName { get; init; }
}
