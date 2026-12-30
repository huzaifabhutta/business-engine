using Engine.Contracts.Reports;
using Engine.Core.Amounts;
using Engine.Runtime.Sales;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Reports;

/// <summary>Remembers what an owner should notice, in the same transaction as the thing itself.</summary>
internal static class ExceptionRecorder
{
    /// <summary>The event of an exception. The cloud learns about it only from here.</summary>
    public const string ExceptionNoted = "exception.noted";

    public static async Task AddAsync(
        ExceptionKind kind, Money amount, Guid subjectId, string? reason, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel,
        DiscountApproval? approval = null)
    {
        var record = new ExceptionRecord(
            moment.Context.SiteId, moment.BusinessDate, moment.Operator.UserId, moment.Operator.Name, kind, amount.Amount, subjectId, reason ?? approval?.Reason)
        {
            ApproverId = approval?.ApproverId,
            ApproverName = approval?.ApproverName,
        };
        await transaction.Reports.AddExceptionAsync(record, moment.Time, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync(ExceptionNoted, moment, record, cancel).ConfigureAwait(false);
    }
}
