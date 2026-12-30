using Engine.Core.Amounts;
using Engine.Runtime.Sales;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlDiscountStore(SqlScope scope) : IDiscountStore
{
    public Task AddAsync(DiscountApproval approval, DateTimeOffset at, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO discount_approvals (approval_id, business_id, site_id, subject_id, amount_paisa, reason, approver_id, approver_name, approved_at)
        VALUES (@id, @business, @site, @subject, @amount, @reason, @approver, @name, @at)
        """,
        cancel, ("id", scope.Ids.Create()), ("business", scope.BusinessId), ("site", scope.SiteId), ("subject", approval.SubjectId),
        ("amount", SqlAmounts.ToPaisa(new Money(approval.Amount))), ("reason", approval.Reason), ("approver", approval.ApproverId),
        ("name", approval.ApproverName), ("at", SqlText.From(at)));

    public async Task<DiscountApproval?> FindAsync(Guid subjectId, decimal amount, CancellationToken cancel) => (await scope.Session.QueryAsync(
        """
        SELECT amount_paisa, reason, approver_id, approver_name FROM discount_approvals
        WHERE business_id = @business AND site_id = @site AND subject_id = @subject AND amount_paisa >= @amount
        ORDER BY approved_at DESC, approval_id DESC LIMIT 1
        """,
        r => new DiscountApproval(subjectId, SqlAmounts.ToMoney(r.GetInt64(0)).Amount, r.GetString(1), r.GetGuid(2), r.GetString(3)),
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("subject", subjectId), ("amount", SqlAmounts.ToPaisa(new Money(amount)))).ConfigureAwait(false)).FirstOrDefault();
}
