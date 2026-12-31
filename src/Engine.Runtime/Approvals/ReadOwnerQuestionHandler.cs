using Engine.Contracts.Approvals;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Approvals;

/// <summary>Answers <see cref="ReadOwnerQuestion"/>.</summary>
public sealed class ReadOwnerQuestionHandler : QueryHandler<ReadOwnerQuestion, OwnerQuestion>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override async Task<OwnerQuestion> HandleAsync(ReadOwnerQuestion query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var question = await transaction.Questions.FindAsync(query.QuestionId, cancel).ConfigureAwait(false)
            ?? throw new RefusedException("owners.question-unknown", "There is no such question.");
        return question.Content.State != OwnerQuestionState.Waiting || await question.IsOpenAsync(moment.Time, transaction, cancel).ConfigureAwait(false)
            ? question.Content
            : question.Content with { State = OwnerQuestionState.Ended };
    }
}
