using Engine.Contracts.Approvals;
using Engine.Runtime.Sales;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Approvals;

/// <summary>What happens at a site to the questions that its staff put to the owners.</summary>
internal static class OwnerQuestions
{
    /// <summary>What everybody at the site hears when a question is over.</summary>
    public const string Answered = "owners.answered";

    /// <summary>Ends what still waits for one order, because nobody needs the answer any more.</summary>
    public static async Task EndAsync(Guid subjectId, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        foreach (var question in (await transaction.Questions.ReadWaitingAsync(cancel).ConfigureAwait(false)).Where(q => q.Content.SubjectId == subjectId))
            await CloseAsync(question, OwnerQuestionState.Ended, null, moment, transaction, cancel).ConfigureAwait(false);
    }

    /// <summary>Notes what became of a question.</summary>
    public static async Task CloseAsync(
        KeptQuestion question, OwnerQuestionState state, string? answeredBy, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var closed = question with { Content = question.Content with { State = state, AnsweredBy = answeredBy } };
        await transaction.Questions.SaveAsync(closed, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync(Answered, moment, new { questionId = closed.Content.QuestionId, state }, cancel).ConfigureAwait(false);
    }

    /// <summary>
    /// Uses the answers that came from the cloud. Everything is checked again, because the order can have changed while the answer was on its way. An
    /// answer that comes again finds its question answered, and changes nothing.
    /// </summary>
    /// <returns>How many discounts were allowed.</returns>
    public static async Task<int> ReceiveAsync(IReadOnlyList<OwnerAnswer> answers, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var approved = 0;
        foreach (var answer in answers)
        {
            if (await transaction.Questions.FindAsync(answer.QuestionId, cancel).ConfigureAwait(false) is not { Content.State: OwnerQuestionState.Waiting } question) continue;
            var isPerson = answer.State is OwnerQuestionState.Approved or OwnerQuestionState.Declined;
            if (!await question.IsOpenAsync(moment.Time, transaction, cancel).ConfigureAwait(false) || (isPerson && !moment.Settings.IsOwner(answer.UserId)))
            {
                await CloseAsync(question, OwnerQuestionState.Ended, null, moment, transaction, cancel).ConfigureAwait(false);
                continue;
            }

            if (answer.State == OwnerQuestionState.Approved)
            {
                var (_, subject, amount, reason, _, _, _, _, _) = question.Content;
                await transaction.Discounts.AddAsync(new DiscountApproval(subject, amount, reason, answer.UserId, answer.Name), moment.Time, cancel).ConfigureAwait(false);
                await transaction.Audit.AddAsync(
                    moment.Context with { UserId = answer.UserId }, "discount.approved", subject, new { amount, reason, isFromAfar = true }, cancel).ConfigureAwait(false);
                approved++;
            }

            await CloseAsync(question, answer.State, isPerson ? answer.Name : null, moment, transaction, cancel).ConfigureAwait(false);
        }

        return approved;
    }
}
