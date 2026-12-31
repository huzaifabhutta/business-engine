using Engine.Contracts.Approvals;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Approvals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Carries out <see cref="AnswerOwnerQuestion"/>.</summary>
public sealed class AnswerOwnerQuestionHandler : CommandHandler<AnswerOwnerQuestion, bool>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.LargeDiscount;

    /// <inheritdoc/>
    public override bool HasEvent => false;

    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(AnswerOwnerQuestion command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var question = await transaction.Questions.FindAsync(command.QuestionId, cancel).ConfigureAwait(false);
        var answer = new OwnerAnswer(
            command.QuestionId, command.IsApproved ? OwnerQuestionState.Approved : OwnerQuestionState.Declined, moment.Operator.UserId, moment.Operator.Name);
        if (question is null
            || !await question.IsOpenAsync(moment.Time, transaction, cancel).ConfigureAwait(false)
            || !await transaction.Questions.AnswerAsync(answer, moment.Time, cancel).ConfigureAwait(false))
        {
            throw new RefusedException("owners.question-ended", "Nobody waits for this answer any more.");
        }

        await transaction.Audit.AddAsync(
            moment.Context, "owners.answered", question.Content.SubjectId, new { question.Content.Amount, command.IsApproved }, cancel).ConfigureAwait(false);
        return command.IsApproved;
    }
}
