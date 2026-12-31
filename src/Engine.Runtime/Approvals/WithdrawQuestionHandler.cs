using Engine.Contracts.Approvals;
using Engine.Contracts.Security;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Approvals;

/// <summary>Carries out <see cref="WithdrawQuestion"/>.</summary>
public sealed class WithdrawQuestionHandler : CommandHandler<WithdrawQuestion, bool>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    public override string OtherPermission => EnginePermissions.Collect;

    /// <inheritdoc/>
    public override bool HasEvent => false;

    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(WithdrawQuestion command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var question = await transaction.Questions.FindAsync(command.QuestionId, cancel).ConfigureAwait(false);
        var isWaiting = question?.Content.State == OwnerQuestionState.Waiting;
        if (isWaiting) await OwnerQuestions.CloseAsync(question!, OwnerQuestionState.Ended, null, moment, transaction, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "owners.withdrawn", question?.Content.SubjectId, new { isWaiting }, cancel).ConfigureAwait(false);
        return isWaiting;
    }
}
